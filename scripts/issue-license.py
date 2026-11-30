"""Issue a perpetual AMCore organization license using the publisher's external PEM key."""
import argparse
import base64
import json
import subprocess
import uuid
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("key", type=Path)
parser.add_argument("organization")
parser.add_argument("output", type=Path)
args = parser.parse_args()
company = args.organization.strip()
if not 1 <= len(company) <= 120 or not company.isprintable():
    parser.error("Ungültiger Firmenname.")
payload = json.dumps({"Product": "AMCore.Desktop", "Organization": company,
                      "LicenseId": str(uuid.uuid4())}, ensure_ascii=False).encode()
signature = subprocess.run(["openssl", "dgst", "-sha256", "-sign", str(args.key)],
                           input=payload, stdout=subprocess.PIPE, check=True).stdout
with args.output.open("x", encoding="utf-8") as output:
    json.dump({k: base64.b64encode(v).decode("ascii")
               for k, v in (("payload", payload), ("signature", signature))}, output)
