"""Reject Windows-risky tracked paths, including .meta files."""
import subprocess
import sys

LIMIT = 190
paths = subprocess.check_output(["git", "ls-files", "-z"]).decode("utf-8").split("\0")
paths = [p for p in paths if p]
# Windows measures paths in UTF-16 code units.
def units(path):
    return len(path.encode("utf-16-le")) // 2

bad = sorted(((units(p), p) for p in paths if units(p) > LIMIT), reverse=True)
for length, path in bad:
    print(f"ERROR {length}/{LIMIT}: {path}")
print(f"Checked {len(paths)} tracked paths; {len(bad)} over {LIMIT}.")
sys.exit(bool(bad))
