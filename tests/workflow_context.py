# /// script
# dependencies = ["websocket-client==1.9.0"]
# ///
"""First-class Context through real publication, native memory and fixture requests."""
import copy
import json
from pathlib import Path
import tempfile
from workflow_invocation import host, publish, finish, row, route, ret, ref


def context(text):
    return {"messages":[{"role":"user","content":[{"kind":"text","text":text}]}]}


def graph(api, name, kind, **configuration):
    activity=dict(row("model",kind,"",[route("done","Done","ret"),route("operational","Propagate","op")]),value=ref("ports.entry.done"),**configuration)
    g=dict(id=name,title=name,start="entry",scheduling="explicit",data=dict(version=2,variables=[]),
        callable=dict(description=name,input=dict(type="schema",contract={"type":"context"}),outcomes=[dict(id="done",label="Done",schema={"type":"context"})],grants=[]),
        rows=[row("entry","Workflow Input","",[route("done","Continue","model")]),activity,ret("ret","ports.model.done.context"),ret("op")])
    return g


def exercise():
    with tempfile.TemporaryDirectory() as temp:
        state=Path(temp)
        with host(state,True) as api:
            for kind in ("Custom Inference","Custom Agent"):
                g=graph(api,kind.lower().replace(' ','-'),kind)
                publish(api,g)
                run=api("run/submit",workflow=g['id'],input={"value":context("explicit-only")},idempotencyKey=g['id'])["runId"]
                completed=finish(api,run)
                result=completed["result"]
                assert result["messages"]==context("explicit-only")["messages"]+[{"role":"assistant","content":[{"kind":"text","text":"fixture: explicit-only"}]}],completed
                usage=api("usage/get",runId=run)
                assert usage['calls']==1,usage
            print("Context native workflow composition and single-request custom execution passed",flush=True)

if __name__=='__main__':exercise()


def provider_replacement(extra_text=""):
    from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
    from threading import Thread
    from workflow_invocation import waiting
    captured=[]
    class Provider(BaseHTTPRequestHandler):
        def log_message(self,*args):pass
        def do_POST(self):
            body=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
            captured.append(body)
            if body['model']=='manage':
                original=json.loads(body['messages'][-1]['content'])
                # An explicitly assigned management workflow uses this fixture request
                # to remove one selected message after tool execution, not before.
                has_result=any(m['role']=='tool' for m in original['messages'])
                replacement={'messages':[m for m in original['messages'] if not has_result or 'DISCARD-UNIQUE' not in json.dumps(m)]}
                message={'role':'assistant','content':json.dumps(replacement)}
            else:
                assert not body.get('previous_response_id') and not body.get('conversation'),body
                requests=[r for r in captured if r['model']=='custom']
                number=len(requests)
                assert [m['role'] for m in body['messages']][:1]==['user'],body
                assert all(m['role']!='system' for m in body['messages']),body
                if number>1: assert 'DISCARD-UNIQUE' not in json.dumps(body),body
                if number<3:
                    assert len(body['tools'])==1,body
                    message={'role':'assistant','tool_calls':[{'id':'call-'+str(number),'type':'function','function':{'name':body['tools'][0]['function']['name'],'arguments':json.dumps({'input':'approval-'+str(number)})}}]}
                else:message={'role':'assistant','content':'finished without discarded history'}
            payload=json.dumps({'id':'reply-'+str(len(captured)),'object':'chat.completion','created':1700000000,'model':body['model'],
                'choices':[{'index':0,'message':message,'finish_reason':'tool_calls' if 'tool_calls' in message else 'stop'}],
                'usage':{'prompt_tokens':24,'completion_tokens':12,'total_tokens':36}}).encode()
            self.send_response(200);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(payload)));self.end_headers();self.wfile.write(payload)
    with tempfile.TemporaryDirectory() as tmp, ThreadingHTTPServer(('127.0.0.1',0),Provider) as server:
        state=Path(tmp);Thread(target=server.serve_forever,daemon=True).start()
        profiles=state/'models.json'
        profiles.write_text(json.dumps([dict(Id=alias,Provider='openai',Model=model,Workflows=workflows,ChatSimulator=True, SimulatorPort=server.server_port)
            for alias,model,workflows in [('custom','custom',['context-durable']),('manage','manage',['context-manager'])]]))
        limits=state/'limits.json';limits.write_text(json.dumps(dict(Calls=12,CumulativeInput=1048576 if extra_text else 262144,CumulativeOutput=8192,Activities=512,Tools=8)))
        configuration={'ORUX_MODEL_PROFILES':str(profiles),'ORUX_LIMITS':str(limits),'ORUX_CAPTURE_EVIDENCE':'false'}
        with host(state,True,configuration=configuration) as api:
            manager=dict(id='context-manager',title='Explicit Context replacement',start='entry',scheduling='explicit',data=dict(version=2,variables=[]),
                callable=dict(description='Retain selected messages',input=dict(type='schema',contract={'type':'context'}),outcomes=[dict(id='done',label='Replacement',schema={'type':'context'})],grants=['model/manage','provider/openai']),
                rows=[row('entry','Workflow Input','',[route('done','Continue','manage')]),
                    dict(row('manage','Managed Inference','',[route('done','Done','ret'),route('operational','Propagate','op')]),model='manage',responseSchema={'type':'context'},value=dict(kind='template',value='{{input}}')),
                    ret('ret','ports.manage.done'),ret('op')])
            m=publish(api,manager)
            from workflow_invocation import typed_graph,text
            child=typed_graph('context-tool',[text('question','ret'),ret('ret','ports.question.done')])
            published=publish(api,child)
            binding='workflow:context-tool@'+published['basis']
            g=graph(api,'context-durable','Custom Agent',model='custom',tools=[binding],contextWorkflow=dict(binding='workflow:context-manager@'+m['basis'],outcome='done'))
            publish(api,g)
            initial=context('DISCARD-UNIQUE');initial['messages']+=context('explicit objective'+extra_text)['messages']
            rid=api('run/submit',workflow=g['id'],input={'value':initial},idempotencyKey='durable')['runId']
            first=waiting(api,rid)
            assert first['description']=='approval-1',first
            api('interaction/respond',interactionId=first['interactionId'],expectedRevision=1,idempotencyKey='first',response='done one')
            second=waiting(api,rid)
            assert second['description']=='approval-2',second
            assert len([r for r in captured if r['model']=='custom'])==2,captured
        # host() terminates with SIGKILL, preserving actual native bookmarks and Context.
        with host(state,True,configuration=configuration) as api:
            restored=waiting(api,rid)
            assert restored['interactionId']==second['interactionId'] and restored['description']==second['description']
            api('interaction/respond',interactionId=restored['interactionId'],expectedRevision=1,idempotencyKey='second',response='done two')
            result=finish(api,rid)['result']
            assert result["messages"][0]["content"][0]["text"] == "explicit objective" + extra_text
            assert 'DISCARD-UNIQUE' not in json.dumps(result),result
            assert len([r for r in captured if r['model']=='custom'])==3,captured
            assert len([r for r in captured if r['model']=='manage'])==3,captured
            assert 'finished without discarded history' in json.dumps(result),result
        server.shutdown()
    print('Actual provider Context replacement, child suspension and SIGKILL recovery passed',flush=True)

if __name__=='__main__':provider_replacement()


def selection_contracts():
    from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
    from threading import Thread
    from workflow_invocation import typed_graph, caller
    from record_queries import records
    captured=[]
    class Provider(BaseHTTPRequestHandler):
        def log_message(self,*args):pass
        def do_POST(self):
            body=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
            captured.append(body)
            mode=body['model']
            message={'role':'assistant','content':'no selection'}
            if mode!='none':
                name=body['tools'][0]['function']['name'] if mode!='unknown' else 'not_assigned'
                message={'role':'assistant','tool_calls':[{'id':'new-call-'+str(i),'type':'function','function':{'name':name,'arguments':json.dumps({'input':'proposed'})}} for i in range(2 if mode=='multiple' else 1)]}
            value=json.dumps({'id':'response','object':'chat.completion','created':1,'model':mode,'choices':[{'index':0,'message':message,'finish_reason':'tool_calls' if 'tool_calls' in message else 'stop'}],'usage':{'prompt_tokens':8,'completion_tokens':4,'total_tokens':12}}).encode()
            self.send_response(200);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(value)));self.end_headers();self.wfile.write(value)
    with tempfile.TemporaryDirectory() as tmp, ThreadingHTTPServer(('127.0.0.1',0),Provider) as server:
        state=Path(tmp);Thread(target=server.serve_forever,daemon=True).start()
        profiles=state/'models.json';profiles.write_text(json.dumps([dict(Id=mode,Provider='openai',Model=mode,Workflows=['dispatch-'+mode,'custom-request'],ChatSimulator=True, SimulatorPort=server.server_port) for mode in ['none','multiple','unknown','request']]+[dict(Id='schema-budget',Provider='openai',Model='schema-budget',Workflows=['schema-budget'],ChatSimulator=True, SimulatorPort=server.server_port,ContextBytes=500)]))
        with host(state,True,configuration={'ORUX_MODEL_PROFILES':str(profiles),'ORUX_CAPTURE_EVIDENCE':'false'}) as api:
            child=typed_graph('selection-child',[ret('ret','ports.entry.done')]);version=publish(api,child)['basis'];binding='workflow:selection-child@'+version
            for mode in ['none','multiple','unknown']:
                call,returns=caller(api,'model','Intelligent Dispatch',binding);call['model']=mode
                design=typed_graph('dispatch-'+mode,[call,*returns]);publish(api,design)
                rid=api('run/submit',workflow=design['id'],input={'value':'select'},idempotencyKey=mode)['runId']
                finish(api,rid,'failed');assert not records(api,rid,'children')
                assert api('usage/get',runId=rid)['calls']==1
            # Budget the expanded provider schema, not merely {type: context}.
            budget=typed_graph('schema-budget',[dict(row('model','Managed Inference','',[route('done','Done','ret'),route('operational','Propagate','op')]),model='schema-budget',responseSchema={'type':'context'},value=ref('ports.entry.done')),ret('ret','ports.model.done'),ret('op')])
            budget['callable']['outcomes'][0]['schema']={'type':'context'}
            publish(api,budget);before=len(captured)
            blocked=api('run/submit',workflow='schema-budget',input={'value':'construct Context'},idempotencyKey='schema-budget')['runId']
            finish(api,blocked,'failed')
            assert api('usage/get',runId=blocked)['calls']==0 and len(captured)==before
            design=graph(api,'custom-request','Custom Inference',model='request',tools=[binding]);publish(api,design)
            rid=api('run/submit',workflow=design['id'],input={'value':context('request only')},idempotencyKey='request')['runId']
            result=finish(api,rid)['result']
            call=result['messages'][-1]['content'][0]
            assert call['kind']=='call' and call['callId']=='new-call-0',result
            assert not records(api,rid,'children') and api('usage/get',runId=rid)['calls']==1
        server.shutdown()
    print('Actual provider invalid Dispatch selections and Custom Inference non-executing calls passed',flush=True)

if __name__=='__main__':selection_contracts()


def management_failure():
    from workflow_invocation import typed_graph
    with tempfile.TemporaryDirectory() as tmp, host(Path(tmp),True) as api:
        for mode in ['failure','other']:
            manager=typed_graph('manager-'+mode,[ret('ret')])
            manager['callable']['input']['contract']={'type':'context'}
            manager['callable']['outcomes']=[dict(id=key,label=key,schema={'type':'context'}) for key in ['done','other']]
            result=ret('ret');result.update(outcome='other' if mode=='other' else 'done',value={'kind':'literal','value':context('replacement')})
            if mode=='failure':
                conversion=dict(row('convert','Convert','',[route('done','Done','ret'),route('operational','Propagate','op')]),responseSchema={'type':'integer'},value={'kind':'convert','to':'integer','from':{'kind':'literal','value':'not-an-integer'}})
                manager['rows']=[row('entry','Workflow Input','',[route('done','Continue','convert')]),conversion,result,ret('op')]
            else:manager['rows']=[row('entry','Workflow Input','',[route('done','Continue','ret')]),result]
            version=publish(api,manager)['basis']
            design=graph(api,'management-'+mode,'Custom Inference',contextWorkflow={'binding':'workflow:'+manager['id']+'@'+version,'outcome':'done'})
            publish(api,design)
            rid=api('run/submit',workflow=design['id'],input={'value':context('must not dispatch')},idempotencyKey=mode)['runId']
            finish(api,rid,'failed')
            assert api('usage/get',runId=rid)['calls']==0
    print('Unsuccessful or unselected Context-management outcomes prevent model dispatch',flush=True)

if __name__=='__main__':management_failure()


def interrupted_request():
    from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
    from threading import Thread, Event
    received=Event();release=Event();requests=[]
    class Provider(BaseHTTPRequestHandler):
        def log_message(self,*args):pass
        def do_POST(self):
            requests.append(json.loads(self.rfile.read(int(self.headers['Content-Length']))));received.set()
            release.wait(10)
            try:
                self.send_response(500);self.end_headers()
            except (BrokenPipeError,ConnectionResetError):pass
    with tempfile.TemporaryDirectory() as tmp, ThreadingHTTPServer(('127.0.0.1',0),Provider) as server:
        state=Path(tmp);Thread(target=server.serve_forever,daemon=True).start()
        profile=state/'models.json';profile.write_text(json.dumps([dict(Id='blocked',Provider='openai',Model='blocked',Workflows=['interrupted-context'],ChatSimulator=True, SimulatorPort=server.server_port)]))
        config={'ORUX_MODEL_PROFILES':str(profile),'ORUX_CAPTURE_EVIDENCE':'false'}
        with host(state,True,configuration=config) as api:
            design=graph(api,'interrupted-context','Custom Agent',model='blocked');publish(api,design)
            rid=api('run/submit',workflow=design['id'],input={'value':context('do not redispatch')},idempotencyKey='interrupt')['runId']
            assert received.wait(10)
        release.set()
        with host(state,True,configuration=config) as api:
            finish(api,rid,'uncertain')
            assert len(requests)==1,requests
        server.shutdown()
    print('Hard termination during Custom Agent provider request remains uncertain without redispatch',flush=True)

if __name__=='__main__':interrupted_request()


def construction_primitives():
    from workflow_invocation import typed_graph
    with tempfile.TemporaryDirectory() as tmp,host(Path(tmp),True) as api:
        create=dict(row('create','Create Context','',[route('done','Done','append')]),value=ref('ports.entry.done'))
        append=dict(row('append','Append Context','',[route('done','Done','select')]),value={'kind':'object','properties':{'context':ref('ports.create.done'),'messages':{'kind':'literal','value':context('selected information')['messages']}}})
        select=dict(row('select','Select Context','',[route('done','Done','ret')]),value={'kind':'object','properties':{'context':ref('ports.append.done'),'indices':{'kind':'literal','value':[1]}}})
        design=typed_graph('context-primitives',[create,append,select,ret('ret','ports.select.done')],{'type':'context'})
        publish(api,design)
        rid=api('run/submit',workflow=design['id'],input={'value':'discard'},idempotencyKey='construct')['runId']
        assert finish(api,rid)['result']==context('selected information')
        assert api('usage/get',runId=rid)['calls']==0
        pending={'messages':[{'role':'assistant','content':[{'kind':'call','callId':'manual','name':'selected_tool','arguments':{}}]}]}
        append['routes']=[route('done','Done','ret')]
        append['value']={'kind':'object','properties':{'context':ref('ports.entry.done'),'messages':{'kind':'literal','value':[{'role':'tool','content':[{'kind':'result','callId':'manual','value':{'accepted':True}}]}]}}}
        manual=typed_graph('context-manual-result',[append,ret('ret','ports.append.done')],{'type':'context'})
        manual['callable']['input']['contract']={'type':'context'}
        publish(api,manual)
        rid=api('run/submit',workflow=manual['id'],input={'value':pending},idempotencyKey='manual')['runId']
        assert finish(api,rid)['result']['messages'][-1]['content'][0]['value']=={'accepted':True}
        assert api('usage/get',runId=rid)['calls']==0
    print('Explicit Context creation, append and selection execute through native typed composition',flush=True)

if __name__=='__main__':construction_primitives()


def direct_text():
    from workflow_invocation import typed_graph
    with tempfile.TemporaryDirectory() as tmp, host(Path(tmp), True) as api:
        load = dict(row('load', 'Load Text', '', [route('done', 'Done', 'ret')]),
                    value=dict(kind='template', value='Review {{input}}'))
        publish(api, typed_graph('load-text', [load, ret('ret', 'ports.load.done')]))
        rid = api('run/submit', workflow='load-text', input={'value': 'this'},
                  idempotencyKey='text')['runId']
        assert finish(api, rid)['result'] == 'Review this'


def skill_context():
    from workflow_invocation import typed_graph
    skill = dict(name='review', description='Review changes', instructions='Check the diff')
    with tempfile.TemporaryDirectory() as tmp, host(Path(tmp), True) as api:
        load = dict(row('skill', 'Load Skill', '', [route('done', 'Done', 'create')]),
                    value=dict(kind='literal', value=skill))
        create = dict(row('create', 'Create Context', '', [route('done', 'Done', 'ret')]),
                      value=dict(kind='object', properties=dict(
                          message=ref('ports.entry.done'), skills=ref('ports.skill.done'),
                          instructions=dict(kind='literal', value='Be concise'))))
        design = typed_graph('with-skill', [load, create, ret('ret', 'ports.create.done')],
                             {'type': 'context'})
        publish(api, design)
        rid = api('run/submit', workflow=design['id'], input={'value': 'Review'},
                  idempotencyKey='skill')['runId']
        expected = context('Review')
        expected['messages'].insert(0, dict(role='system', content=[dict(kind='text', text='Be concise')]))
        assert finish(api, rid)['result'] == dict(expected, skills=[skill])
        create['value'] = dict(kind='literal', value=dict(message='Review', skills=[skill]))
        literal = typed_graph('literal-context', [create, ret('ret', 'ports.create.done')],
                              {'type': 'context'})
        publish(api, literal)
        rid = api('run/submit', workflow=literal['id'], input={'value': 'ignored'},
                  idempotencyKey='literal')['runId']
        assert finish(api, rid)['result'] == dict(context('Review'), skills=[skill])


def skill_requests(prepare_environment=None, *, binary=None):
    from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
    from threading import Thread
    from workflow_invocation import typed_graph
    captured = []

    class Provider(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def do_POST(self):
            body = json.loads(self.rfile.read(int(self.headers['Content-Length'])))
            captured.append(body)
            message = dict(role='assistant', content='done')
            if body.get('tools') and len(captured) == 1:
                call = dict(name='read_skill', arguments='{"name":"review"}')
                message = dict(role='assistant', tool_calls=[dict(id='read1', type='function', function=call)])
            payload = json.dumps(dict(id='reply', object='chat.completion', created=1700000000,
                model='check', choices=[dict(index=0, message=message,
                    finish_reason='tool_calls' if 'tool_calls' in message else 'stop')],
                usage=dict(prompt_tokens=24, completion_tokens=12, total_tokens=36))).encode()
            self.send_response(200)
            self.send_header('Content-Type', 'application/json')
            self.send_header('Content-Length', str(len(payload)))
            self.end_headers()
            self.wfile.write(payload)

    with tempfile.TemporaryDirectory() as tmp, ThreadingHTTPServer(('127.0.0.1', 0), Provider) as server:
        state = Path(tmp)
        Thread(target=server.serve_forever, daemon=True).start()
        profiles = state/'models.json'
        cases = [('Custom Agent', None), ('Custom Inference', None),
                 ('Managed Agent', None), ('Managed Inference', None),
                 ('Custom Agent', 'alwaysInclude'), ('Managed Agent', 'alwaysInclude')]
        inherit = prepare_environment is not None
        if inherit:
            state = state / "state"
            state.mkdir(mode=0o700)
            prepare_environment(state, binary)
            cases = [("Managed Agent", None), ("Managed Agent", "alwaysInclude")]
        workflows = ['skill-test-' + str(i) for i in range(len(cases))]
        profiles.write_text(json.dumps([dict(Id='check', Provider='openai', Model='check',
            Workflows=workflows, ChatSimulator=True, SimulatorPort=server.server_port)]))
        directory = state/'skills'/'review'
        directory.mkdir(parents=True)
        (directory/'SKILL.md').write_text('---\nname: review\ndescription: Review changes\n---\nSECRET-BODY')
        config = {'ORUX_MODEL_PROFILES': str(profiles), 'ORUX_SKILLS': str(directory.parent)}
        with host(state, True, binary=binary, configuration=config) as api:
            for name, (kind, loading) in zip(workflows, cases):
                captured.clear()
                value = 'Review this'
                if kind.startswith('Custom'):
                    design = graph(api, name, kind, model='check')
                    value = dict(context(value), skills=[dict(name='review',
                        description='Review changes', instructions='SECRET-BODY')])
                else:
                    model = dict(row('model', kind, '', [route('done', 'Done', 'ret')]),
                                 model='check', skills=[] if inherit else ['review'], value=ref('ports.entry.done'))
                    design = typed_graph(name, [model, ret('ret', 'ports.model.done')])
                if loading:
                    design['rows'][1]['skillLoading'] = loading
                publish(api, design)
                options = {}
                if inherit:
                    options['sessionId'] = api('session/start', workflow=name, environmentId='lab')['sessionId']
                rid = api('run/submit', workflow=name, input={'value': value},
                          idempotencyKey=name, **options)['runId']
                finish(api, rid)
                if inherit:
                    assert "Be precise" in json.dumps(captured[0]['messages']), captured
                if kind.endswith('Agent') and not loading:
                    assert 'Review changes' in json.dumps(captured[0]), captured
                    assert 'SECRET-BODY' not in json.dumps(captured[0])
                    assert 'SECRET-BODY' in json.dumps(captured[1]['messages']), captured
                else:
                    assert not captured[0].get('tools')
                    assert 'SECRET-BODY' in json.dumps(captured[0]['messages']), captured


def inference_skill_policy():
    from workflow_invocation import typed_graph
    with tempfile.TemporaryDirectory() as tmp, host(Path(tmp), True) as api:
        model = dict(row('model', 'Managed Inference', '', [route('done', 'Done', 'ret')]),
                     value=ref('ports.entry.done'))
        for design in [typed_graph('fixed-managed', [model, ret('ret', 'ports.model.done')]),
                       graph(api, 'fixed-custom', 'Custom Inference')]:
            design['rows'][1]['skillLoading'] = 'onDemand'
            saved = api('workflow/manage/save', id=design['id'], design=design, revision=0, dataVersion=2)
            errors = api('workflow/manage/check', id=design['id'], revision=saved['revision'])['errors']
            assert any('Only agents can load skills on demand' in error for error in errors), errors


if __name__ == '__main__':
    direct_text()
    skill_context()
    skill_requests()
    inference_skill_policy()
    print("Direct bindings, skill loading and inference policy passed.", flush=True)
