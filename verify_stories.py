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
    post(admin,emp,person('Special',['WellnessSpecialist','FrontDeskEmployee']))
    post(admin,emp,person('Desk','FrontDeskEmployee'))
    assert 'Choose at least' in post(admin,emp,person('Other','Unknown'),200)
    allroles=['SystemAdministrator','FrontDeskEmployee','WellnessSpecialist','FitnessInstructor','ChildcareCoordinator']
    def owner(roles):return form(Id=1,Name='Owner',Email='admin@example.com',Roles=roles)
    post(admin,emp,owner(allroles))
    assert all(k in get(admin,'/account') for k in (emp,cust,'/records'))
    def checked(i):
        html=BeautifulSoup(get(admin,emp+'?edit='+str(i)),'html.parser')
        return {x['value'] for x in html.select('input[name="Input.Roles"][checked]')}
    assert checked(1)==set(allroles)
    assert 'cannot remove' in post(admin,emp,owner(allroles[1:]),200)
    assert 'Choose at least' in post(admin,emp,owner([]),200)
    assert checked(2)==set(allroles[1:3])
    special=login('Special@example.com')
    desk=login('Desk@example.com')
    assert desk.get(base+emp).status_code==403
    assert desk.get(base+svc).status_code==403
    post(desk,cust,person('Unauthorized','SystemAdministrator'),403)
    post(desk,cust,person('Alex'))
    post(desk,cust,person('Chris'))
    assert 'already uses' in post(desk,cust,person('Alex'),200)
    post(desk,cust,form(Id=2,Name='Alex Doe',Email='alex2@example.com',Phone='701-555-0172'))
    assert 'Alex Doe' in get(desk,cust+'?q=doe')
    alex=login('alex2@example.com')
    assert alex.get(base+cust).status_code==403
    print('US-13 customer creation, duplicate prevention, search, edit and login passed')
    con=sqlite3.connect(db)
    sid=con.execute("select Id from AspNetUsers where NormalizedEmail='SPECIAL@EXAMPLE.COM'").fetchone()[0]
    def assign(action):post(admin,links,dict(operation=action,specialist=sid,client=2))
    assign('assign')
    def change(roles):
        post(admin,emp,form(Id=2,Name='Special',Email='Special@example.com',Roles=roles))
        assert checked(2)==set(roles)
    assert cust in get(special,'/account')
    change(['WellnessSpecialist','FitnessInstructor'])
    assert special.get(base+cust).status_code==403
    assert cust not in get(special,'/account')
    url='/records?client=2'
    assert 'Alex Doe' in get(special,'/records')
    assert special.get(base+'/records?client=3').status_code==403
    assert 'Enter progress notes' in post(special,url,form(Progress=' '),200)
    assert '<progress' not in get(special,url) and 'Input.Score' not in get(special,url)
    post(special,url,form(Progress='First',Recommendation='Original'))
    assert 'Record saved' in get(special,url)
    edit=url+'&edit=1'
    v=BeautifulSoup(get(special,edit),'html.parser').select_one('[name="Input.Version"]')['value']
    post(special,url,form(Id=1,Version=v,Progress='Revised',Recommendation='Follow up'))
    assert 'entry changed' in post(special,url,form(Id=1,Version=v,Progress='stale'),200)
    personal=get(alex,'/records')
    assert 'Revised' in personal and 'Follow up' in personal and '<progress' not in personal and 'Save record' not in personal
    post(alex,url,form(Progress='blocked'),403,'/account/login')
    post(special,'/records?client=3',form(Progress='blocked'),403,url)
    post(special,url,form(Recommendation='Schedule follow-up'))
    post(special,url,form(Progress='Completed session'))
    history=get(alex,'/records')
    assert 'Schedule follow-up' in history and 'Completed session' in history and 'Revised' in history
    assign('remove')
    assert special.get(base+url).status_code==403
    assign('assign')
    change(['FrontDeskEmployee','FitnessInstructor'])
    assert special.get(base+url).status_code==403
    assert con.execute('select count(*) from ClientAssignments').fetchone()[0]==0
    get(special,cust)
    print('Multiple roles, selection, assignment retention, removal and navigation passed')
    print('US-10 assignment, history, validation, editing, member privacy and revocation passed')
    post(admin,emp,form(Id=3,Name='Desk Worker',Email='Desk@example.com',Roles='FitnessInstructor'))
    assert desk.get(base+cust).status_code==403
    print('US-15 staff accounts, role and permission changes passed')
    details=form(Name='Balance',Description='Group training',Price='12.50',Unit='session',Minutes=30,Hours='Mondays')
    post(admin,svc,{**details,'Input.Price':'-1'},200)
    post(admin,svc,details)
    post(admin,svc,{**details,'Input.Id':3,'Input.Price':'15.50'})
    assert 'Balance' in get(admin,'/services') and '15.50' in get(admin,'/services')
    con.execute("insert into Appointments(MemberId,EmployeeId,ServiceOfferingId,StartsAt,EndsAt,Status,PaymentStatus) values(2,2,3,'2030-04-15','2030-04-16','Booked','Pending')")
    con.commit()
    def toggle(op):post(admin,svc+'?handler=Visibility',dict(id=3,actionName=op),source=svc)
    toggle('remove')
    assert 'Resolve open' in get(admin,svc)
    con.execute("update Appointments set Status='Completed'")
    con.commit()
    toggle('remove')
    assert 'Balance' not in get(admin,'/services')
    toggle('restore')
    assert 'Balance' in get(admin,'/services')
    con.close()
    print('US-16 create, validate, edit, protect bookings, remove and restore passed')
finally:
    app.terminate()
    app.wait()
