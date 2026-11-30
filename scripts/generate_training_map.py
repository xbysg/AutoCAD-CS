"""Generate the small original arena in the scene format used by AutoCAD-CS."""
import json
from pathlib import Path


def box_planes(x, y, low, high):
    return [[1, 0, 0, -x], [-1, 0, 0, -x], [0, 1, 0, -y],
            [0, -1, 0, -y], [0, 0, 1, low], [0, 0, -1, -high]]


planes = box_planes(600, 500, 0, 256)
nodes = [[i, i + 1 if i < 5 else -2, -1, i, 1] for i in range(6)]
clipnodes = []
for x, y, low, high in [(584, 484, 36, 220), (584, 484, 18, 238)]:
    offset, root = len(planes), len(clipnodes)
    planes.extend(box_planes(x, y, low, high))
    clipnodes.extend([[offset + i, root + i + 1 if i < 5 else -1, -2] for i in range(6)])


def face(index, points, normal, s, t):
    return {"id": index, "points": points, "normal": normal, "texture": 0,
            "s": s + [0], "t": t + [0]}


faces = [
    face(0, [[-600,-500,0],[-600,500,0],[-600,500,256],[-600,-500,256]], [1,0,0], [0,1,0], [0,0,1]),
    face(1, [[600,-500,0],[600,500,0],[600,500,256],[600,-500,256]], [-1,0,0], [0,1,0], [0,0,1]),
    face(2, [[-600,-500,0],[600,-500,0],[600,-500,256],[-600,-500,256]], [0,1,0], [1,0,0], [0,0,1]),
    face(3, [[-600,500,0],[600,500,0],[600,500,256],[-600,500,256]], [0,-1,0], [1,0,0], [0,0,1]),
    face(4, [[-600,-500,0],[600,-500,0],[600,500,0],[-600,500,0]], [0,0,1], [1,0,0], [0,1,0]),
    face(5, [[-600,-500,256],[600,-500,256],[600,500,256],[-600,500,256]], [0,0,-1], [1,0,0], [0,1,0]),
]
entities = []
for classname, x in [("info_player_deathmatch", -400), ("info_player_start", 400)]:
    for y in [-320, -160, 0, 160, 320]:
        entities.append({"classname": classname, "origin": f"{x} {y} 36"})

scene = {
    "name": "training", "textures": [{"name": "training", "width": 64, "height": 64,
                                         "colors": [0xaaa69a] * 64}],
    "faces": faces, "planes": planes, "nodes": nodes, "leaves": [-2, -1], "root": 0,
    "worldFirstFace": 0, "worldFaceCount": 6, "entities": entities,
    "clipnodes": clipnodes, "playerClipRoots": [0], "duckClipRoots": [6], "pointClipRoots": [0],
    "visibility": ["", "AQ=="], "leafFaces": [[], list(range(6))],
    "bounds": [[-600,-500,0],[600,500,256]],
    "navigation": [{"id": 1, "flags": 0, "box": [-560,-460,0,560,460,0],
                    "heights": [0,0], "links": [], "place": "Training"}],
    "route": [[-360,0,64],[360,0,64],[360,200,64]],
    "bombSites": [[150,-250,64],[150,250,64]],
    "botGoals": [[-300,0,64],[0,-300,64],[0,300,64],[300,0,64]],
    "terroristYaw": 1.5707963267948966, "counterYaw": -1.5707963267948966,
}
path = Path(__file__).resolve().parent.parent / "assets" / "training-scene.json"
path.write_text(json.dumps(scene, separators=(",", ":")) + "\n", encoding="utf-8")
