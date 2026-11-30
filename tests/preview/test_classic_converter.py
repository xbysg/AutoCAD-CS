import importlib.util
import math
from pathlib import Path
import struct
import unittest


path = Path(__file__).resolve().parents[2] / "scripts" / "convert_classic_maps.py"
spec = importlib.util.spec_from_file_location("classic_maps", path)
converter = importlib.util.module_from_spec(spec)
spec.loader.exec_module(converter)


def nav_fixture():
    data = bytearray(struct.pack("<IIIH", 0xFEEDFACE, 5, 100, 1))
    name = b"BombsiteA\0"
    data.extend(struct.pack("<H", len(name)) + name + struct.pack("<I", 2))
    for area_id, x0, x1 in [(1, 0.0, 160.0), (2, 160.0, 320.0)]:
        data.extend(struct.pack("<IB8f", area_id, 0, x0, 0, 0, x1, 160, 0, 0, 0))
        for direction in range(4):
            neighbor = 2 if area_id == 1 and direction == 1 else 1 if area_id == 2 and direction == 3 else None
            data.extend(struct.pack("<I", 1 if neighbor else 0))
            if neighbor:
                data.extend(struct.pack("<I", neighbor))
        if area_id == 1:
            data.extend(struct.pack("<BI3fB", 1, 7, 10, 20, 30, 1))
            data.extend(struct.pack("<BIIBIB", 1, 1, 2, 1, 2, 2))
            data.extend(struct.pack("<IIBIBBIB", 1, 1, 0, 2, 2, 1, 7, 128))
        else:
            data.extend(struct.pack("<BBI", 0, 0, 0))
        data.extend(struct.pack("<H", 1))
    return bytes(data)


class NavTests(unittest.TestCase):
    def test_reads_areas_links_and_skips_optional_records(self):
        source_size, areas = converter.parse_nav(nav_fixture())
        self.assertEqual(source_size, 100)
        self.assertEqual([area["id"] for area in areas], [1, 2])
        self.assertEqual(areas[0]["box"], [0.0, 0.0, 0.0, 160.0, 160.0, 0.0])
        self.assertEqual(areas[0]["links"], [[2, 1]])
        self.assertEqual(areas[1]["links"], [[1, 3]])
        self.assertEqual(areas[0]["place"], "BombsiteA")

    def test_rejects_invalid_or_truncated_navigation_data(self):
        data = nav_fixture()
        for bad in [b"not a nav file", data[:-3], b"\0\0\0\0" + data[4:]]:
            with self.assertRaises(ValueError):
                converter.parse_nav(bad)

    def test_accepts_trailing_extension_data_after_complete_areas(self):
        source_size, areas = converter.parse_nav(nav_fixture() + b"extra navigation metadata")
        self.assertEqual(source_size, 100)
        self.assertEqual(len(areas), 2)


class BspTests(unittest.TestCase):
    def test_spawn_heading_uses_goldsrc_angles(self):
        entities = [{"classname": "info_player_deathmatch", "angles": "0 271 0"}]
        self.assertAlmostEqual(converter.spawn_yaw(entities, "info_player_deathmatch"), math.radians(90-271))
        entities[0] = {"classname": "info_player_deathmatch", "angle": "180"}
        self.assertAlmostEqual(converter.spawn_yaw(entities, "info_player_deathmatch"), -math.pi/2)

    def test_reads_goldsrc_lump_and_rejects_invalid_headers(self):
        header = struct.pack("<i", 30) + struct.pack("<ii", 124, 3) + struct.pack("<ii", 0, 0) * 14
        self.assertEqual(converter.read_bsp_lumps(header + b"{}\0")[0], b"{}\0")
        for bad in [header[:-1], struct.pack("<i", 29) + header[4:], header]:
            with self.assertRaises(ValueError):
                converter.read_bsp_lumps(bad)

    def test_decompresses_visibility_and_checks_bounds(self):
        self.assertEqual(converter.decode_pvs(b"\xaa\x00\x02\x01", 0, 4), b"\xaa\x00\x00\x01")
        self.assertEqual(converter.decode_pvs(b"", -1, 2), b"\xff\xff")
        for bad in [b"", b"\x00", b"\x00\x00", b"\x00\x05"]:
            with self.assertRaises(ValueError):
                converter.decode_pvs(bad, 0, 4)


if __name__ == "__main__":
    unittest.main()
