import os,hashlib,secrets
def pair(prefix):
    value=secrets.token_hex(32)
    return {prefix+'_KEY':value,prefix+'_HASH':hashlib.sha256(value.encode()).hexdigest().upper()}
values={name:'Aa1!'+secrets.token_hex(32) for name in ('DB_PASSWORD','MQ_PASSWORD','ADMIN_PASSWORD','VIEWER_PASSWORD','OPERATOR_PASSWORD','JWT_SECRET')}
values.update(pair('API'))
values.update(pair('GENERATOR'))
with os.fdopen(os.open('.env',os.O_WRONLY|os.O_CREAT|os.O_EXCL,0o600),'w') as env:
    for name,value in values.items():
        env.write(name+'='+value+'\n')
