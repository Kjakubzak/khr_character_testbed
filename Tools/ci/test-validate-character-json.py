#!/usr/bin/env python3
"""Unit tests for validate-character-json.py. Needs a glTF spec checkout in $GLTF_SPEC (see that script)."""
import importlib.util
import os
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("validator", Path(__file__).with_name("validate-character-json.py"))
validator = importlib.util.module_from_spec(spec)
spec.loader.exec_module(validator)
SPEC_ROOT = os.environ.get("GLTF_SPEC")


@unittest.skipUnless(SPEC_ROOT, "set GLTF_SPEC to a glTF checkout with specification/ and extensions/")
class VisibilityHintRoleTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.schemas = validator.Schemas(SPEC_ROOT)

    def validate(self, hint):
        root = {"asset": {"version": "2.0"}, "extensionsUsed": ["KHR_node_visibility_hint"],
                "nodes": [{"name": "Head", "extensions": {"KHR_node_visibility_hint": hint}}]}
        errors, warnings = validator.validate(self.schemas, root)
        return sorted({code for code, _ in errors}), warnings

    def test_roles_alone_is_valid(self):
        self.assertEqual(self.validate({"roles": ["third_person"]}), ([], []))

    def test_legacy_role_beside_roles_is_only_a_warning(self):
        codes, warnings = self.validate({"roles": ["third_person"], "role": "third_person"})
        self.assertEqual(codes, [])
        self.assertTrue(any("legacy 'role'" in warning for warning in warnings), warnings)

    def test_legacy_role_without_roles_is_an_error(self):
        codes, _ = self.validate({"role": "third_person"})
        self.assertEqual(codes, ["HINT_WITHOUT_ROLES", "SCHEMA"])

    def test_always_with_other_roles_is_a_warning(self):
        codes, warnings = self.validate({"roles": ["always", "first_person"]})
        self.assertEqual(codes, [])
        self.assertTrue(any("'always'" in warning for warning in warnings), warnings)


@unittest.skipUnless(SPEC_ROOT, "set GLTF_SPEC to a glTF checkout with specification/ and extensions/")
class CharacterDesignationTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.schemas = validator.Schemas(SPEC_ROOT)

    def codes(self, root):
        errors, _ = validator.validate(self.schemas, root)
        return sorted({code for code, _ in errors})

    def asset(self, used=("KHR_character", "KHR_character_skeleton_mapping")):
        return {"asset": {"version": "2.0"}, "extensionsUsed": list(used), "nodes": [{"name": "Hips"}],
                "extensions": {"KHR_character_skeleton_mapping": {
                    "skeletalRigMappings": {"vrm1_humanoid": {"hips": {"node": 0}}}}}}

    def test_listing_with_a_dependent_is_valid(self):
        self.assertEqual(self.codes(self.asset()), [])

    def test_dependent_without_the_listing_is_an_error(self):
        self.assertEqual(self.codes(self.asset(used=["KHR_character_skeleton_mapping"])), ["DEPENDENCY"])

    def test_root_object_is_a_legacy_object_error(self):
        root = self.asset()
        root["extensions"]["KHR_character"] = {}
        self.assertEqual(self.codes(root), ["LEGACY_OBJECT"])

    def test_node_object_is_a_placement_error(self):
        root = self.asset()
        root["nodes"][0]["extensions"] = {"KHR_character": {}}
        self.assertEqual(self.codes(root), ["PLACEMENT"])

    def test_asset_object_is_a_placement_error(self):
        root = self.asset()
        root["asset"]["extensions"] = {"KHR_character": {}}
        self.assertEqual(self.codes(root), ["PLACEMENT"])

    def test_material_object_is_a_placement_error(self):
        root = self.asset()
        root["materials"] = [{"name": "Skin", "extensions": {"KHR_character": {}}}]
        self.assertEqual(self.codes(root), ["PLACEMENT"])

    def test_object_inside_extras_is_not_glTF(self):
        root = self.asset()
        root["nodes"][0]["extras"] = {"extensions": {"KHR_character": {}}}
        self.assertEqual(self.codes(root), [])


if __name__ == "__main__":
    unittest.main()
