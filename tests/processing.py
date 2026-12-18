import time
from local_api import call
run=call('simulations',dict(scenario='Slow',count=12))
path='simulations/'+run['id']+'/results'
for _ in range(35):
 data=call(path)
 if data['processing']>=2:break
 time.sleep(.15)
assert data['processing']>=2,'Expected concurrent visible deliveries'
print('Concurrent events',data['processing'])
