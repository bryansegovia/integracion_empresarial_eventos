import time
from local_api import call
queues=call('queues')
assert len(queues)==3 and all(isinstance(q.get('ready'),int) for q in queues)
for scenario,kind,priority,ops in [('Normal','shipment.requested','normal',1),('Conflict','invoice.requested','high',1),('RateLimit','order.created','normal',3),('Poison','order.created','high',2),('Duplicate','order.cancelled','high',2)]:
 run=call('simulations',dict(count=3,eventType=kind,priority=priority,scenario=scenario,rate=10))
 for _ in range(90):
  stats=call('simulations/'+run['id']+'/results')
  if stats['generated'] and stats['completed']+stats['deadLetter']==3:break
  time.sleep(.3)
 assert stats['operations']==ops*3 and stats['accepted']==3
 assert stats['rejected']==(3 if scenario=='Conflict' else 0)
 assert stats['deadLetter']==(3 if scenario=='Poison' else 0)
 assert stats['durationMs']>0
 assert all(e['priority']==priority and e['eventType']==kind for e in stats['events'])
 if scenario=='Poison':
  ids=[e['id'] for e in stats['events']]
  assert call('dead-letter/reprocess-batch',ids)['reprocessed']==3
 print(kind,scenario,'OK')
