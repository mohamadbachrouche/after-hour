#!/bin/bash
# Runs inside the Unity Docker image on GitHub (.github/workflows/checks.yml): activates the free Unity Personal licence
# with UNITY_EMAIL + UNITY_PASSWORD, compiles, runs the EditMode and PlayMode tests, and gives the licence back.
# Results: TestResults/*.xml, logs: Logs/batch/. The workflow prints the summary with tools/py/test_summary.py.
cd "$(dirname "$0")/../.." || exit 1
CLIENT=/opt/unity/Editor/Data/Resources/Licensing/Client/Unity.Licensing.Client
OUT="$(mktemp)"

# the licence is tied to the machine id, which is the same in every copy of the image
dbus-uuidgen > /etc/machine-id && mkdir -p /var/lib/dbus && ln -sf /etc/machine-id /var/lib/dbus/machine-id

finish() {
  "$CLIENT" --return-ulf >/dev/null 2>&1 || echo "::warning::The Unity licence was not given back. If later runs cannot activate, sign out of old computers in the Unity account."
  chown -R "$(stat -c %u:%g .)" Library Logs TestResults 2>/dev/null   # root in here, a normal user outside
}
trap finish EXIT
trap 'exit 130' INT TERM

for try in 1 2 3; do
  "$CLIENT" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >"$OUT" 2>&1 && break
  if [ $try = 3 ]; then
    tail -20 "$OUT"
    echo "::error::Unity could not activate the licence. Check the secrets UNITY_EMAIL and UNITY_PASSWORD; an account that asks for a code at login (2FA) does not work."
    exit 1
  fi
  sleep $((try * 20))
done
echo "Unity licence activated"
unset UNITY_EMAIL UNITY_PASSWORD   # Unity and the project code must not see the login

mkdir -p TestResults
tools/compile.sh || exit 1
CODE=0
for p in EditMode PlayMode; do
  tools/unity.sh "test-$p" -runTests -testPlatform $p -testResults "$PWD/TestResults/$p.xml" || CODE=1
done
exit $CODE
