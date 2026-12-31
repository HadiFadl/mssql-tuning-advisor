"""Regression checks for the planning and archive review gates."""
import json
import unittest
from pathlib import Path
from unittest.mock import patch

import plan


class PlanValidationTests(unittest.TestCase):
    def test_monitoring_work_is_review_gated(self):
        cards, state = plan.read_graph()
        self.assertEqual(state["M1-P-R"]["state"], "blocked")
        for card in cards:
            if card["milestone"] == "M2" and card["id"] != "M2-R":
                self.assertIn("M1-P-R", plan.ancestors(card["id"], cards))

    def test_archive_byte_change_is_detected(self):
        original = Path.read_bytes

        def tampered(path):
            data = original(path)
            if path.name == "00_Daily_Check_Summary.sql":
                return data + b"not original"
            return data

        with patch.object(Path, "read_bytes", tampered):
            with self.assertRaisesRegex(ValueError, "DBA original changed"):
                plan.verify_monitoring_inventory()

    def test_owner_approval_cannot_be_inferred_from_test_result(self):
        original = plan.read_json

        def staged(relative):
            result = original(relative)
            if relative == "progress.json":
                result["M1-P-R"] = {
                    "state": "done", "evidence": ["Automated tests passed."], "remaining": ""
                }
            return result

        with patch.object(plan, "read_json", staged):
            with self.assertRaisesRegex(ValueError, "explicit owner approval"):
                plan.read_graph()

    def test_task_inventory_matches_index(self):
        cards, _ = plan.read_graph()
        index = json.loads((plan.ROOT / "tasks/index.json").read_text(encoding="utf-8"))
        self.assertEqual(cards, index)
        self.assertEqual(len(cards), 39)


if __name__ == "__main__":
    unittest.main()
