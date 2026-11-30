"""Convert user-supplied GoldSrc BSP and navigation data into scene assets."""

import argparse
import base64
import json
import math
from pathlib import Path
import re
import struct


def read_bsp_lumps(data):
    if len(data) < 124 or struct.unpack_from("<i", data)[0] != 30:
        raise ValueError("Expected a GoldSrc version-30 BSP file")
    lumps = []
    for index in range(15):
        offset, length = struct.unpack_from("<ii", data, 4 + index * 8)
        if offset < 0 or length < 0 or offset + length > len(data):
            raise ValueError("BSP lump lies outside the file")
        lumps.append(data[offset:offset+length])
    return lumps


def decode_pvs(data, offset, size):
    if offset == -1:
        return b"\xff" * size
    if offset < 0 or offset >= len(data):
        raise ValueError("Invalid visibility offset")
    result = bytearray()
    while len(result) < size:
        if offset >= len(data):
            raise ValueError("Truncated visibility data")
        value = data[offset]
        offset += 1
        if value:
            result.append(value)
            continue
        if offset >= len(data):
            raise ValueError("Truncated visibility run")
        run = data[offset]
        offset += 1
        if run == 0 or len(result) + run > size:
            raise ValueError("Invalid visibility run")
        result.extend(b"\0" * run)
    return bytes(result)


class Reader:
    def __init__(self, data):
        self.data = data
        self.offset = 0

    def take(self, length):
        if length < 0 or self.offset + length > len(self.data):
            raise ValueError("Truncated source file")
        result = self.data[self.offset:self.offset+length]
        self.offset += length
        return result

    def read(self, fmt):
        size = struct.calcsize("<" + fmt)
        values = struct.unpack("<" + fmt, self.take(size))
        return values[0] if len(values) == 1 else values


def parse_nav(data):
    """Read GoldSrc version-5 NAV areas and their cardinal connections."""
    source = Reader(data)
    magic, version, source_size = source.read("III")
    if magic != 0xFEEDFACE or version != 5:
        raise ValueError("Expected a GoldSrc version-5 NAV file")
    places = [""]
    for _ in range(source.read("H")):
        size = source.read("H")
        if not 1 <= size <= 256:
            raise ValueError("Invalid NAV place length")
        places.append(source.take(size).rstrip(b"\0").decode("utf-8", errors="replace"))
    count = source.read("I")
    if not 0 < count <= len(data) // 40:
        raise ValueError("Invalid NAV area count")
    areas = []
    for _ in range(count):
        area_id, flags = source.read("IB")
        box = list(source.read("6f"))
        heights = list(source.read("2f"))
        links = []
        for direction in range(4):
            link_count = source.read("I")
            if link_count > (len(data) - source.offset) // 4:
                raise ValueError("Invalid NAV link count")
            links.extend([[source.read("I"), direction] for _ in range(link_count)])
        source.take(source.read("B") * 17)  # hiding spots
        source.take(source.read("B") * 14)  # approach areas
        encounters = source.read("I")
        if encounters > (len(data) - source.offset) // 11:
            raise ValueError("Invalid NAV encounter count")
        for _ in range(encounters):
            source.take(10)  # from/to area IDs and directions
            source.take(source.read("B") * 5)
        place = source.read("H")
        if place >= len(places):
            raise ValueError("Invalid NAV place reference")
        areas.append({"id": area_id, "flags": flags, "box": box, "heights": heights,
                      "links": links, "place": places[place]})
    ids = {area["id"] for area in areas}
    if len(ids) != len(areas) or any(link[0] not in ids for area in areas for link in area["links"]):
        raise ValueError("Invalid NAV area reference")
    return source_size, areas


def records(data, fmt):
    size = struct.calcsize("<" + fmt)
    if len(data) % size:
        raise ValueError("Invalid BSP record size")
    return list(struct.iter_unpack("<" + fmt, data))


def read_entities(data):
    text = data.decode("latin-1")
    return [dict(re.findall(r'"([^"\r\n]+)"\s*"([^"\r\n]*)"', block))
            for block in re.findall(r"\{([^{}]*)\}", text)]


def read_textures(data):
    if len(data) < 4:
        raise ValueError("Missing BSP texture table")
    count = struct.unpack_from("<i", data)[0]
    if count <= 0 or count > (len(data)-4)//4:
        raise ValueError("Invalid BSP texture count")
    textures = []
    for index in range(count):
        offset = struct.unpack_from("<i", data, 4+index*4)[0]
        if offset < 0 or offset+40 > len(data):
            raise ValueError("Missing BSP texture header")
        raw_name, width, height, mip0, mip1, mip2, mip3 = struct.unpack_from("<16s6I", data, offset)
        name = raw_name.split(b"\0", 1)[0].decode("latin-1")
        if not width or not height or width > 4096 or height > 4096:
            raise ValueError("Invalid BSP texture dimensions")
        if not mip3:
            # The geometry is usable without an external WAD; preserve its material name.
            colors = [0xAAAAAA] * 64
        else:
            mw, mh = max(1, width//8), max(1, height//8)
            pixels = offset+mip3
            palette = pixels+mw*mh
            if palette+2 > len(data):
                raise ValueError("Truncated BSP texture")
            entries = struct.unpack_from("<H", data, palette)[0]
            palette += 2
            if entries < 256 or palette+entries*3 > len(data):
                raise ValueError("Truncated BSP texture palette")
            colors = []
            for y in range(8):
                for x in range(8):
                    color_index = data[pixels+min(mh-1, y*mh//8)*mw+min(mw-1, x*mw//8)]
                    r, g, b = data[palette+color_index*3:palette+color_index*3+3]
                    colors.append((r<<16)|(g<<8)|b)
        textures.append({"name": name, "width": width, "height": height, "colors": colors})
    return textures


def spawn_yaw(entities, classname):
    spawn = next((e for e in entities if e.get("classname") == classname), {})
    try:
        angles = spawn.get("angles", "").split()
        angle = spawn.get("angle", angles[1] if len(angles) > 1 else "0")
        return math.radians(90-float(angle))
    except ValueError:
        return math.pi/2


def choose_bomb_sites(entities, models, areas):
    sites = []
    for entity in entities:
        if entity.get("classname") != "func_bomb_target" or not entity.get("model", "").startswith("*"):
            continue
        model = models[int(entity["model"][1:])]
        x0,y0,z0,x1,y1,z1 = model[:6]
        cx, cy = (x0+x1)/2, (y0+y1)/2
        candidates = []
        for area in areas:
            a = area["box"]
            x, y = (a[0]+a[3])/2, (a[1]+a[4])/2
            if area["flags"] & 3 or a[3]-a[0] < 32 or a[4]-a[1] < 32:
                continue
            if x0 <= x <= x1 and y0 <= y <= y1:
                z = (a[2]+a[5]+area["heights"][0]+area["heights"][1])/4
                candidates.append(((x-cx)**2+(y-cy)**2+(z-z0)**2, area, [x,y,z+64]))
        if not candidates:
            raise ValueError("No walkable navigation area in bomb target")
        _, area, position = min(candidates, key=lambda item: item[0])
        sites.append((area["place"], position, [list(model[:3]), list(model[3:6])]))
    if len(sites) != 2:
        raise ValueError("Expected exactly two bomb targets")
    sites.sort(key=lambda item: ("bombsitea" not in item[0].lower(), item[0]))
    return [position for _, position, _ in sites], [bounds for _, _, bounds in sites]


def convert_scene(bsp_data, nav_data, map_id):
    lumps = read_bsp_lumps(bsp_data)
    source_size, navigation = parse_nav(nav_data)
    if source_size != len(bsp_data):
        raise ValueError("NAV data belongs to a different BSP version")
    planes = [list(row[:4]) for row in records(lumps[1], "4fi")]
    vertices = [list(row) for row in records(lumps[3], "3f")]
    raw_nodes = records(lumps[5], "ihh6hHH")
    nodes = [[n[0],n[1],n[2],n[9],n[10]] for n in raw_nodes]
    texinfo = records(lumps[6], "8fii")
    raw_faces = records(lumps[7], "HhiHH4Bi")
    clipnodes = [list(row) for row in records(lumps[9], "ihh")]
    raw_leaves = records(lumps[10], "ii6hHH4B")
    leaves = [leaf[0] for leaf in raw_leaves]
    marks = [value[0] for value in records(lumps[11], "H")]
    edges = records(lumps[12], "HH")
    surfedges = [value[0] for value in records(lumps[13], "i")]
    models = records(lumps[14], "9f7i")
    if not models or not raw_nodes or not raw_leaves:
        raise ValueError("BSP world geometry is missing")
    textures = read_textures(lumps[2])
    entities = read_entities(lumps[0])
    world = models[0]
    world_first, world_count = world[14], world[15]
    visual_models, solid_models, model_offsets = set(), set(), {}
    solid_types = {"func_wall","func_breakable","func_door","func_door_rotating","func_pushable","func_train"}
    visible_types = solid_types | {"func_illusionary","func_water"}
    for entity in entities:
        model_name = entity.get("model", "")
        if not model_name.startswith("*"):
            continue
        index = int(model_name[1:])
        if not 0 < index < len(models):
            raise ValueError("Invalid brush model reference")
        offset = tuple(map(float, entity.get("origin", "0 0 0").split()))
        if len(offset) != 3:
            raise ValueError("Invalid brush model origin")
        model_offsets[index] = offset
        transparent = int(entity.get("rendermode", "0")) != 0 and float(entity.get("renderamt", "0")) <= 0
        if entity.get("classname") in visible_types and not transparent:
            visual_models.add(index)
        if entity.get("classname") in solid_types:
            solid_models.add(index)
    face_ids = set(range(world_first,world_first+world_count))
    face_offsets = {}
    for index in visual_models:
        model = models[index]
        for face_id in range(model[14], model[14]+model[15]):
            face_ids.add(face_id)
            face_offsets[face_id] = model_offsets[index]
    faces = []
    for face_id in sorted(face_ids):
        plane_id, side, first, count, info_id, *_ = raw_faces[face_id]
        info = texinfo[info_id]
        texture_id = info[8]
        if not 0 <= texture_id < len(textures):
            raise ValueError("Invalid BSP face texture")
        material = textures[texture_id]["name"].lower()
        if material in {"sky","clip","origin","null","skip","hint","aaatrigger"} or count < 3:
            continue
        points = []
        offset = face_offsets.get(face_id, (0, 0, 0))
        for edge_id in surfedges[first:first+count]:
            edge = edges[abs(edge_id)]
            vertex = vertices[edge[0] if edge_id >= 0 else edge[1]]
            points.append([vertex[i] + offset[i] for i in range(3)])
        if len(points) != count:
            raise ValueError("Truncated BSP face edges")
        normal = planes[plane_id][:3]
        if side:
            normal = [-v for v in normal]
        s, t = list(info[:4]), list(info[4:8])
        s[3] -= sum(s[i]*offset[i] for i in range(3))
        t[3] -= sum(t[i]*offset[i] for i in range(3))
        faces.append({"id":face_id,"points":points,"normal":normal,"texture":texture_id,"s":s,"t":t})
    if not faces:
        raise ValueError("No renderable BSP faces")

    pvs_size = ((world[13]+63)//64)*8
    visibility = [""]
    for leaf in raw_leaves[1:world[13]+1]:
        visibility.append(base64.b64encode(decode_pvs(lumps[4],leaf[1],pvs_size)).decode("ascii"))
    visibility.extend([""]*(len(raw_leaves)-len(visibility)))
    leaf_faces = [marks[leaf[8]:leaf[8]+leaf[9]] for leaf in raw_leaves]
    def translated_root(root, offset, tree):
        if root < 0 or not any(offset):
            return root
        copied = {}
        def copy_node(index):
            if index < 0:
                return index
            if index in copied:
                return copied[index]
            node = tree[index]
            result = len(tree)
            copied[index] = result
            tree.append(None)
            plane = planes[node[0]]
            shifted = list(plane)
            shifted[3] += sum(plane[i]*offset[i] for i in range(3))
            plane_id = len(planes)
            planes.append(shifted)
            clone = list(node)
            clone[0] = plane_id
            clone[1] = copy_node(node[1])
            clone[2] = copy_node(node[2])
            tree[result] = clone
            return result
        return copy_node(root)
    def roots(hull):
        tree = nodes if hull == 0 else clipnodes
        result = [world[9+hull]]
        for index in sorted(solid_models):
            result.append(translated_root(models[index][9+hull], model_offsets[index], tree))
        return [root for root in result if root >= 0]
    sites, bomb_zones = choose_bomb_sites(entities, models, navigation)
    t_spawns = [e for e in entities if e.get("classname") == "info_player_deathmatch" and "origin" in e]
    ct_spawns = [e for e in entities if e.get("classname") == "info_player_start" and "origin" in e]
    if len(t_spawns) < 5 or len(ct_spawns) < 5:
        raise ValueError("Both teams need five player spawns")
    def eye(entity):
        x,y,z = map(float,entity["origin"].split())
        return [x,y,z+28]
    t_eye, ct_eye = eye(t_spawns[0]), eye(ct_spawns[0])
    return {"name":map_id,"textures":textures,"faces":faces,"planes":planes,"nodes":nodes,
            "leaves":leaves,"root":world[9],"worldFirstFace":world_first,"worldFaceCount":world_count,
            "entities":entities,"clipnodes":clipnodes,"playerClipRoots":roots(1),"duckClipRoots":roots(3),
            "pointClipRoots":roots(0),"visibility":visibility,"leafFaces":leaf_faces,
            "bounds":[list(world[:3]),list(world[3:6])],"navigation":navigation,
            "route":[t_eye,ct_eye,sites[0]],"bombSites":sites,"bombZones":bomb_zones,"botGoals":sites+[t_eye,ct_eye],
            "terroristYaw":spawn_yaw(entities,"info_player_deathmatch"),
            "counterYaw":spawn_yaw(entities,"info_player_start")}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bsp", type=Path, required=True)
    parser.add_argument("--nav", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    scene = convert_scene(args.bsp.read_bytes(),args.nav.read_bytes(),args.bsp.stem)
    args.output.write_text(json.dumps(scene,ensure_ascii=False,separators=(",",":"))+"\n",encoding="utf-8")
    print(f"{args.bsp.stem}: {len(scene['faces'])} faces, {len(scene['navigation'])} nav areas -> {args.output}")


if __name__ == "__main__":
    main()
