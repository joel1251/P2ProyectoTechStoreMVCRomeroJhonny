from __future__ import annotations

import argparse
import importlib.util
import sys
import unittest
from pathlib import Path


SCRIPT_PATH = Path(__file__).with_name("seed_db.py")


def load_seed_module():
    spec = importlib.util.spec_from_file_location("seed_db", SCRIPT_PATH)
    assert spec is not None
    assert spec.loader is not None
    module = importlib.util.module_from_spec(spec)
    sys.modules["seed_db"] = module
    spec.loader.exec_module(module)
    return module


class SeedDistributionTests(unittest.TestCase):
    def test_official_distribution_is_exactly_one_million(self):
        seed_db = load_seed_module()
        config = seed_db.OFFICIAL_CONFIG

        self.assertEqual(config.ventas, 300_000)
        self.assertEqual(config.ventas_un_detalle, 253_024)
        self.assertEqual(config.ventas_dos_detalles, 46_976)
        self.assertEqual(config.detalle_ventas, 346_976)
        self.assertEqual(config.movimientos_inventario, 347_476)
        self.assertEqual(config.total, 1_000_000)

    def test_production_database_is_blocked_by_default(self):
        seed_db = load_seed_module()
        args = argparse.Namespace(dbname="techstoredb", allow_production=False)

        with self.assertRaises(SystemExit):
            seed_db.guard_database_name(args)


if __name__ == "__main__":
    unittest.main()
