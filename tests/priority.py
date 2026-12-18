"""Run against an isolated Compose project using the default 3:1 worker settings."""
import os
import subprocess
import time
from local_api import call

if not os.getenv("COMPOSE_PROJECT_NAME", "").startswith("neivoqa"):
    raise SystemExit("Only run on an isolated neivoqa project")
def compose(action):
    subprocess.run(["docker","compose",action,"worker"],check=True)

compose("stop")
try:
    run=call("simulations",dict(scenario="Slow",eventType="invoice.requested",priority="mixed",count=24,rate=60))
    path="simulations/"+run["id"]+"/results"
    for _ in range(100):
        ready={row["priority"]:row["ready"] for row in call("queues")}
        if ready["normal"]==ready["high"]==12:break
        time.sleep(.2)
    assert ready["normal"]==ready["high"]==12
finally:
    compose("start")
for _ in range(150):
    data=call(path)
    if data["processing"]==4:break
    time.sleep(.1)
first=[e["priority"] for e in data["events"] if e["state"]=="Processing"]
print("Concurrent high",first.count("high"),"normal",first.count("normal"))
assert first.count("high")==3 and first.count("normal")==1
for _ in range(90):
    data=call(path)
    if data["completed"]==24:break
    time.sleep(.5)
assert data["completed"]==24 and data["operations"]==24
print("All 24 operations completed")
