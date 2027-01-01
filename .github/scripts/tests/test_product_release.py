import runpy
import unittest
from pathlib import Path
from unittest.mock import Mock, patch


SCRIPTS = Path(__file__).resolve().parents[1]
CHANGELOG = runpy.run_path(str(SCRIPTS / "release-changelog.py"))
ATTEMPT = runpy.run_path(str(SCRIPTS / "release-attempt.py"))
PREPARE = runpy.run_path(str(SCRIPTS / "prepare-release.py"))


class ReleaseChangelogTests(unittest.TestCase):
    def setUp(self):
        self.text = (
            "# Changelog\n\n## [Unreleased]\n\n- Future notes.\n\n"
            "## [1.0.1] - 2026-12-31\n\n- Prepared notes.\n\n"
            "## [1.0.0] - 2026-12-27\n\nAdopted baseline.\n"
        )

    def test_extracts_only_matching_prepared_notes(self):
        parse = CHANGELOG["prepared_release"]
        self.assertEqual(parse(self.text, "v1.0.1"), {"version": "v1.0.1", "notes": "- Prepared notes."})
        for tag in ("v1.0.0", "v1.0.2", "v01.0.1"):
            with self.subTest(tag=tag), self.assertRaises(ValueError):
                parse(self.text, tag)

    def test_rejects_empty_or_invalid_sections(self):
        parse = CHANGELOG["prepared_release"]
        for text in (self.text.replace("- Prepared notes.", ""), self.text.replace("2026-12-31", "2026-02-31")):
            with self.assertRaises(ValueError):
                parse(text, "v1.0.1")


class ReleaseAttemptTests(unittest.TestCase):
    def setUp(self):
        self.accept = ATTEMPT["accept"]
        self.store = Mock()
        self.request = dict(tag="v1.0.1", tag_object="tag-sha", commit="source", notes="Notes", image="staging-digest")
        tag_check = patch.dict(self.accept.__globals__, check_tag=Mock())
        tag_check.start()
        self.addCleanup(tag_check.stop)

    def test_first_attempt_requires_evidence_and_uses_create_precondition(self):
        with self.assertRaisesRegex(ValueError, "No eligible staging evidence"):
            self.accept(self.store, None, "0", dict(self.request, image=None))
        self.store.write.assert_not_called()
        record = self.accept(self.store, None, "0", self.request)
        self.store.write.assert_called_once_with(record, "0")
        self.assertEqual(record["phase"], "accepted")

    def test_retry_reuses_original_digest_after_evidence_expires(self):
        accepted = dict(self.request, phase="deployed", revision="revision")
        self.assertEqual(self.accept(self.store, accepted, "9", dict(self.request, image=None)), accepted)
        self.store.write.assert_not_called()

    def test_rejects_pending_conflicts_stale_versions_and_moved_tags(self):
        accepted = dict(self.request, phase="accepted")
        with self.assertRaisesRegex(ValueError, "pending release"):
            self.accept(self.store, accepted, "9", dict(self.request, tag="v1.0.2"))
        with self.assertRaisesRegex(ValueError, "stale"):
            self.accept(self.store, dict(accepted, tag="v1.0.2", phase="published"), "9", self.request)
        with self.assertRaisesRegex(ValueError, "differs"):
            self.accept(self.store, accepted, "9", dict(self.request, tag_object="moved"))
        self.store.write.assert_not_called()

    def test_existing_release_must_match_exact_notes_and_identity(self):
        publish = ATTEMPT["publish"]
        existing = Mock(return_value={"draft": False, "prerelease": False, "body": "Unrelated notes"})
        with patch.dict(publish.__globals__, read_json=existing), patch.dict(
            "os.environ", {"GITHUB_REPOSITORY": "example/repo", "GH_TOKEN": "test"},
        ):
            with self.assertRaisesRegex(ValueError, "does not match"):
                publish(self.request)
            existing.return_value["body"] = "Notes\n\nSource: `source`\n\nImage: `staging-digest`"
            publish(self.request)
        self.assertEqual(existing.call_count, 2)


class ReleaseEvidenceTests(unittest.TestCase):
    def test_absent_candidate_is_distinguished_from_a_valid_digest(self):
        candidate = PREPARE["candidate"]
        with patch.dict(candidate.__globals__, api=Mock(return_value=[{"workflow_runs": []}])):
            self.assertIsNone(candidate("source"))


if __name__ == "__main__":
    unittest.main()
