"""Prints the result of Unity test runs (NUnit XML). Usage: test_summary.py <results.xml> [more.xml ...]
Exit 1 when a test failed, a file is missing (Unity stopped before the tests) or no test passed."""
import os
import sys
import xml.etree.ElementTree as ET

ok = True
for path in sys.argv[1:]:
    name = os.path.splitext(os.path.basename(path))[0]
    try:
        run = ET.parse(path).getroot()
    except (OSError, ET.ParseError) as e:
        print(f"{name}: NO RESULTS {e}")
        ok = False
        continue
    print(f"{name}: {run.get('result')} total={run.get('total')} passed={run.get('passed')} "
          f"failed={run.get('failed')} skipped={run.get('skipped')}")
    for case in run.iter("test-case"):
        if case.get("result") == "Failed":
            message = (case.findtext("failure/message") or "").strip()[:300]
            print(f"  FAIL {case.get('fullname')} :: {message}")
    if run.get("failed") != "0" or not int(run.get("passed") or 0):
        ok = False
sys.exit(0 if ok else 1)
