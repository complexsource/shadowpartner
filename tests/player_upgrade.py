"""Replay a saved run across real previous installations and the new WebGL pack."""
from io import BytesIO
from pathlib import Path
import subprocess
import sys
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
PACK = 'hosting/release/player.zip'

with tempfile.TemporaryDirectory(prefix="echo-upgrade-") as root:
    current=Path(root)/'new'
    with ZipFile(ROOT/PACK) as new:
        new.extractall(current)
    for ref in ['a5b0a4b','356ce68','04a50ad','6fed7c7','2ed337c']:
        old_data=subprocess.check_output(['git','show',ref+':'+PACK],cwd=ROOT)
        prior=Path(root)/ref
        with ZipFile(BytesIO(old_data)) as old:
            old.extractall(prior)
        for engine in sys.argv[1:] or ['chrome','webkit']:
            print('Upgrade from',ref,'in',engine,flush=True)
            subprocess.run([sys.executable,'-B','-u','tests/runner_web.py',str(current/'web'),engine,
                            '--upgrade',str(prior/'web'),'--check-shell'],cwd=ROOT,check=True,timeout=270)
