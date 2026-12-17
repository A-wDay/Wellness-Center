"""Run from the web directory after dotnet build. Uses only disposable data."""
import requests, subprocess, tempfile, time, secrets, os, sqlite3, socket
from bs4 import BeautifulSoup
tmp=tempfile.TemporaryDirectory()
db=tmp.name+'/test.db'
with socket.socket() as port:
    port.bind(('127.0.0.1',0))
    base='http://127.0.0.1:'+str(port.getsockname()[1])
os.environ.update(ConnectionStrings__WellnessCenter='Data Source='+db,ASPNETCORE_ENVIRONMENT='Development',ASPNETCORE_URLS=base)
cmd=['dotnet','bin/Debug/net10.0/WellnessCenterManagementSystem.dll']
app=subprocess.Popen(cmd,stdout=subprocess.DEVNULL)
pw=secrets.token_hex(14)+'Az1!'
def get(s,path):
    r=s.get(base+path)
    assert r.status_code==200,(path,r.status_code,r.text[:300])
    return r.text
def post(s,path,fields,expected=302,source=None):
    html=BeautifulSoup(get(s,source or path),'html.parser')
    fields['__RequestVerificationToken']=html.select_one('[name=__RequestVerificationToken]')['value']
    r=s.post(base+path,data=fields,allow_redirects=False)
    assert r.status_code==expected,(path,r.status_code,BeautifulSoup(r.text,'html.parser').get_text(strip=True)[:500])
    return r.text
def form(**kw):return {'Input.'+k:v for k,v in kw.items()}
def login(email):
    s=requests.Session()
    post(s,'/account/login',form(Email=email,Password=pw))
    return s
def person(name,role=None):
    return form(Name=name,Email=name+'@example.com',Roles=role,Password=pw)
try:
    for _ in range(100):
        if app.poll() is not None: raise RuntimeError("Startup failed")
        try:requests.get(base);break
        except requests.ConnectionError:time.sleep(.12)
    post(requests.Session(),'/account/register',form(FullName='Owner',Email='admin@example.com',Password=pw,ConfirmPassword=pw))
    subprocess.run(cmd+['--bootstrap-admin','admin@example.com'],check=True,stdout=subprocess.DEVNULL)
    admin=login('admin@example.com')
    emp,cust,svc,links=['/staff/'+k for k in ('employees','customers','services','assignments')]
    assert emp in get(admin,'/account')

    post(admin,emp,person('Coordinator','ChildcareCoordinator'))
    att='/staff/attendance'
    assert admin.get(base+att).status_code==403
    c=login('Coordinator@example.com')
    assert att in get(c,'/account')
    for name in ['Guardian','Other']:
        post(requests.Session(),'/account/register',form(FullName=name,Email=name+'@example.com',Password=pw,ConfirmPassword=pw))
    guardian=login('Guardian@example.com')
    other=login('Other@example.com')
    con=sqlite3.connect(db)
    gid=con.execute("select Id from Members where Name='Guardian'").fetchone()[0]
    assert guardian.get(base+att).status_code==403
    fields={'Registration.'+k:v for k,v in dict(FullName='Example Child',DateOfBirth='2019-01-15',GuardianMemberId=gid,AdultVerified='true',GuardianPhone='701-555-0123',AuthorizedPickupNames='Example Guardian').items()}
    for key,value in [('AdultVerified','false'),('GuardianMemberId',999),('GuardianMemberId','')]:
        post(c,att+'?handler=Register',{**fields,'Registration.'+key:value},200,att)
    assert con.execute('select count(*) from ChildRegistrations').fetchone()[0]==0
    post(c,att+'?handler=Register',fields,source=att)
    view=att+'?childId=1'
    assert 'Example Child' in get(c,view)
    assert 'already registered' in post(c,att+'?handler=Register',{**fields,'Registration.FullName':' EXAMPLE   child '},200,att)
    post(c,att+'?handler=CheckIn',dict(ChildId=1),source=view)
    assert 'Currently checked in' in get(c,view)
    assert 'Example Child' in get(guardian,'/account')
    assert 'Example Child' not in get(other,'/account')
    checkout=dict(ChildId=1,PickupPersonId=1,visitId=1,identityVerified='true')
    url=att+'?handler=CheckOut'
    assert 'Verify the pickup' in post(c,url,{**checkout,'identityVerified':'false'},200,view)
    assert 'authorized for this child' in post(c,url,{**checkout,'PickupPersonId':999},200,view)
    post(c,url,checkout,source=view)
    assert 'Picked up by Example Guardian' in get(c,view)
    assert 'Not checked in' in get(guardian,'/account')
    assert 'already been checked out' in post(c,url,checkout,200,view)
    post(c,att+'?handler=CheckIn',dict(ChildId=1),source=view)
    assert 'visit has changed' in post(c,url,checkout,200,view)
    print('Guardian association, registration, privacy, attendance and stale checkout passed')
    con.close()
finally:
    app.terminate()
    app.wait()
