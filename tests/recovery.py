import subprocess
import time
from local_api import call
def compose(*args):
 subprocess.run(['docker','compose',*args],check=True)
for service in ['rabbitmq','worker']:
 try:
  if service=='rabbitmq':compose('stop',service)
  run=call('simulations',dict(scenario='Slow',count=8))
  path='simulations/'+run['id']+'/results'
  for _ in range(120):
   current=call(path)
   if current['accepted']==8 and (service=='rabbitmq' or current['processing']>0):break
   time.sleep(.1)
  assert current['accepted']==8
  if service=='worker':compose('kill','-s','SIGKILL',service)
  data=call(path)
  assert data['accepted']==8 and data['completed']<8
  if service=='rabbitmq':assert data['operations']==0
 finally:
  compose('start',service)
 for _ in range(90):
  data=call(path)
  if data['completed']==8:break
  time.sleep(1)
 assert data['completed']==8 and data['operations']==24
 print(service,'recovered')
