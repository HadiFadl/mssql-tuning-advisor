import unittest
import advisor as a


class TestAdvisor(unittest.TestCase):
    def setUp(self):
        self.b = a.example()
        self.case = self.b["case"]
        self.index = self.case["indexes"][0]

    def test_worked_cost(self):
        r = a.analyze(self.b)
        self.assertEqual(r["regular"], dict(calls=1200, cpu_ms=36000, duration_ms=240000,
                                           read_pages=1800000))
        self.assertEqual(r["mean_duration_ms"], 200)
        self.assertEqual(r["priority_points"], 18.5)
        self.assertIsNone(r["measured_savings"])

    def test_separate_categories_and_types(self):
        r = a.analyze(self.b)
        self.assertEqual(r["wait_ms"], {"Buffer IO": 3600, "Lock": 150})
        self.assertEqual(r["all_regular"]["calls"], 4200)
        self.assertEqual(r["all_regular"]["cpu_ms"], 180000)
        self.assertEqual(r["all_regular"]["duration_ms"], 1200000)
        self.assertEqual(r["all_regular"]["read_pages"], 12000000)

    def test_unweighted_averages_are_wrong(self):
        self.b["runtime"] = self.b["runtime"][:2]
        for n, r, avg in ((100, self.b["runtime"][0], 10000), (1, self.b["runtime"][1], 1000000)):
            r.update(count_executions=n, avg_duration=avg)
        self.assertAlmostEqual(a.analyze(self.b)["mean_duration_ms"], 2000/101)

    def test_missing_wait_capture(self):
        self.b["waits"] = []
        self.assertIsNone(a.analyze(self.b)["wait_ms"])

    def test_idempotent_grain_replacement(self):
        facts, waits, _ = a.rollup(self.b)
        self.assertEqual(len(facts), 6)
        snapshot = dict(facts)
        snapshot.update(a.rollup(self.b)[0])
        self.assertEqual(snapshot, facts)
        self.b["runtime"][0]["count_executions"] = 301
        snapshot.update(a.rollup(self.b)[0])
        self.assertEqual(snapshot["demo-1",420,1,0]["calls"], 601)

    def test_queries_cannot_share_a_plan_id_in_one_epoch(self):
        self.b["runtime"][0]["query_id"] = 88
        with self.assertRaises(ValueError):
            a.rollup(self.b)

    def test_reset_counter(self):
        self.assertEqual(a.delta(10, 24), 14)
        self.assertIsNone(a.delta(10, 1))
        self.assertIsNone(a.delta(5, 7, False))
        self.assertIsNone(a.delta(None, 5))

    def test_missing_scope(self):
        self.b["window"]["complete"] = False
        r = a.analyze(self.b)
        self.assertIsNone(r["priority_points"])
        self.assertEqual(r["action"], "collect_more_evidence")

    def test_zero_denominator(self):
        for row in self.b["runtime"]:
            row["avg_cpu_time"] = 0
        self.assertIsNone(a.analyze(self.b)["priority_points"])

    def test_bad_source(self):
        self.b["runtime"][0]["avg_cpu_time"] = None
        with self.assertRaises(ValueError):
            a.analyze(self.b)

    def test_no_queries(self):
        self.b["runtime"] = []
        r = a.analyze(self.b)
        self.assertIsNone(r["mean_duration_ms"])
        self.assertEqual(r["action"], "collect_more_evidence")

    def test_implicit_coverage(self):
        self.assertEqual(a.analyze(self.b)["action"], "test_rewrite_suppress_covered_index")
        self.case["clustered_key"] = []
        self.assertEqual(a.analyze(self.b)["action"], "compare_rewrite_and_index_in_lab")

    def test_reversed_prefix(self):
        self.index["keys"] = [3,2]
        self.assertEqual(a.analyze(self.b)["action"], "compare_rewrite_and_index_in_lab")

    def test_filtered_disabled_hypothetical(self):
        for k, v in (("filtered", True), ("enabled", False), ("hypothetical", True)):
            with self.subTest(flag=k):
                original = self.index[k]
                self.index[k] = v
                self.assertEqual(a.analyze(self.b)["action"], "compare_rewrite_and_index_in_lab")
                self.index[k] = original

    def test_missing_include(self):
        self.index["includes"] = []
        self.assertEqual(a.analyze(self.b)["action"], "compare_rewrite_and_index_in_lab")

    def test_blocking_first(self):
        self.case["blocking_evidence"] = True
        self.assertEqual(a.analyze(self.b)["action"], "investigate_blocking")

    def test_unknown_semantics_or_stale_catalog(self):
        for k in ("bound","utc_datetime2","schema_current","validated_year_domain","catalog_complete"):
            with self.subTest(flag=k):
                self.case[k] = False
                self.assertEqual(a.analyze(self.b)["action"], "manual_review")
                self.case[k] = True

    def test_growth_is_not_regression(self):
        self.assertFalse(a.regression(dict(calls=100,duration_ms=50000),dict(calls=400,duration_ms=200000)))
        self.assertTrue(a.regression(dict(calls=100,duration_ms=50000),dict(calls=100,duration_ms=100000)))
        self.assertIsNone(a.regression(dict(calls=10,duration_ms=50000),dict(calls=100,duration_ms=100000)))

    def test_synthetic_only(self):
        self.b["synthetic"] = False
        with self.assertRaises(ValueError):
            a.analyze(self.b)


if __name__ == "__main__":
    unittest.main()
