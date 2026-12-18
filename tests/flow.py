import time
from local_api import call
for scenario in ['Normal','Transient','LostResponse','Permanent','Duplicate']:
 run=call('simulations',dict(scenario=scenario,count=4))
 for _ in range(60):
  data=call('simulations/'+run['id']+'/results')
  if data['generated'] and data['completed']+data['deadLetter']==4:break
  time.sleep(.5)
 assert data['accepted']==4 and data['deadLetter']==(4 if scenario=='Permanent' else 0),data
 assert data['operations']==(8 if scenario=='Permanent' else 12),data
 if scenario=='Duplicate':assert data['duplicates']==4
 if scenario=='Permanent':
  for item in data['events']:
   call('dead-letter/'+item['id']+'/reprocess',{})
   assert call('events/'+item['id'])['attempts']
 print(scenario,'OK')
