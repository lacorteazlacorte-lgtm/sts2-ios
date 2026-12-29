"""Shared Godot PCKPacker helper for Regent asset build scripts."""
from __future__ import annotations
import io
import json
import os
import subprocess
import sys
import tempfile

BUILDER_SCRIPT = '''extends SceneTree

func _init() -> void:
	var job_path := OS.get_environment("REGENT_JOB")
	var job_file := FileAccess.open(job_path, FileAccess.READ)
	if job_file == null:
		push_error("cannot read job file " + job_path)
		quit(1)
		return
	var job = JSON.parse_string(job_file.get_as_text())
	job_file.close()
	if typeof(job) != TYPE_DICTIONARY:
		push_error("job file is not a JSON object")
		quit(1)
		return

	var out_path: String = job["out"]
	var packer := PCKPacker.new()
	var err := packer.pck_start(out_path)
	if err != OK:
		push_error("pck_start failed: %d" % err)
		quit(1)
		return

	var count := 0
	for entry in job["entries"]:
		var target: String = entry["target"]
		var source: String = entry["source"]
		err = packer.add_file(target, source)
		if err != OK:
			push_error("add_file failed for %s: %d" % [target, err])
			quit(1)
			return
		count += 1

	err = packer.flush()
	if err != OK:
		push_error("flush failed: %d" % err)
		quit(1)
		return

	print("REGENT_PACKED ", count, " ", out_path)
	quit(0)
'''


def find_godot(explicit: str | None) -> str:
    candidates = []
    if explicit:
        candidates.append(explicit)
    for name in ("GODOT", "GODOT_BIN"):
        value = os.environ.get(name)
        if value:
            candidates.append(value)
    root = "E:/sts2_port/godot"
    if os.path.isdir(root):
        for folder in sorted(os.listdir(root)):
            for exe in (
                "Godot_v4.5.1-stable_mono_win64_console.exe",
                "Godot_v4.5.1-stable_mono_win64.exe",
                "Godot_v4.5.1-stable_mono_linux.x86_64",
                "godot",
            ):
                candidates.append(os.path.join(root, folder, exe))
    for candidate in candidates:
        if candidate and os.path.isfile(candidate):
            return candidate
    raise SystemExit("cannot find a Godot binary; pass --godot")



def build_pack(godot: str, entries: list[dict[str, str]], out_path: str) -> None:
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="regent_pack_") as work:
        project_dir = os.path.join(work, "project")
        os.makedirs(project_dir, exist_ok=True)
        with io.open(os.path.join(project_dir, "project.godot"), "w", encoding="utf-8", newline="\n") as handle:
            handle.write('config_version=5\n\n[application]\n\nconfig/name="regent_pack"\n')
        with io.open(os.path.join(project_dir, "builder.gd"), "w", encoding="utf-8", newline="\n") as handle:
            handle.write(BUILDER_SCRIPT)
        job = {"out": os.path.abspath(out_path), "entries": entries}
        job_path = os.path.join(work, "job.json")
        with io.open(job_path, "w", encoding="utf-8", newline="\n") as handle:
            json.dump(job, handle)
        environment = dict(os.environ)
        environment["REGENT_JOB"] = os.path.abspath(job_path)
        result = subprocess.run(
            [godot, "--headless", "--path", project_dir, "--script", "builder.gd"],
            env=environment,
            capture_output=True,
            encoding="utf-8",
            errors="replace",
            timeout=900,
        )
        if "REGENT_PACKED" not in (result.stdout or ""):
            sys.stderr.write(result.stdout or "")
            sys.stderr.write(result.stderr or "")
            raise SystemExit("PCKPacker run did not report success")
        for line in (result.stdout or "").splitlines():
            if line.startswith("REGENT_PACKED"):
                print(line.strip())

