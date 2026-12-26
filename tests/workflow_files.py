"""Exercise environment file loading in a disposable registered home."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile

from workflow_invocation import ROOT, host, publish, finish, row, route, ret, ref, typed_graph


def prepare(state, binary):
    root = state.parent
    home = root/(state.name + '-home')
    home.mkdir(mode=0o700)
    (home/'b.txt').write_text('second')
    (home/'a.txt').write_text('first')
    (home/'link.txt').symlink_to(home/'a.txt')
    skill = home/'.agents/skills/nested/review'
    skill.mkdir(parents=True)
    (skill/'SKILL.md').write_text('---\nname: review\ndescription: "Review changes"\ndisable-model-invocation: true\n---\nSECRET-BODY')
    (home/'AGENTS.md').write_text('Be precise')
    for index in range(3):
        other = home/f'.agents/skills/extra-{index}'
        other.mkdir()
        (other/'SKILL.md').write_text(
            f'---\nname: extra-{index}\ndescription: Check Unicode\n---\n' + 'é'*6000)
    env = dict(os.environ, ORUX_STATE=str(state), XDG_CONFIG_HOME=str(root/'config'))
    for args in [('setup', '--non-interactive'), ('environment', 'register', 'lab', str(home),
                                                   '--grant-environment', '--inherit-guidance')]:
        subprocess.run([binary, '--admin', *args], env=env, check=True)


def exercise(binary):
    with tempfile.TemporaryDirectory() as tmp:
        state = Path(tmp)/'state'
        state.mkdir(mode=0o700)
        prepare(state, binary)
        with host(state, True, binary=binary) as api:
            load = dict(row('load', 'Load Text', '', [route('done', 'Done', 'ret')]),
                        value=ref('ports.entry.done'), fileSource=dict(separator='|'))
            publish(api, typed_graph('file-text', [load, ret('ret', 'ports.load.done')]))
            session = api('session/start', workflow='file-text', environmentId='lab')['sessionId']

            def run(name, path, status='completed'):
                rid = api('run/submit', workflow=name, sessionId=session, input={'value': path},
                          idempotencyKey='read-'+os.urandom(8).hex() + name)['runId']
                return finish(api, rid, status).get('result')

            assert run('file-text', './*.txt') == 'first|second'
            assert run('file-text', './a.txt') == 'first'
            run('file-text', '../config', 'failed')
            run('file-text', '/etc/passwd', 'failed')
            run('file-text', 'link.txt', 'failed')
            run('file-text', 'missing.*', 'failed')
            load.update(kind='Load Skill', routes=[route('done', 'Done', 'create')])
            del load['fileSource']['separator']
            create = dict(row('create', 'Create Context', '', [route('done', 'Done', 'ret')]),
                          value=dict(kind='object', properties=dict(
                              message=ref('input'), skills=ref('ports.load.done'))))
            publish(api, typed_graph('file-skill', [load, create, ret('ret', 'ports.create.done')],
                                     {'type': 'context'}))
            result = run('file-skill', './.agents/skills/**/SKILL.md')
            assert len(result['skills']) == 4
            assert result['skills'][-1] == dict(name='review', description='Review changes',
                                             instructions='SECRET-BODY'), result


if __name__ == '__main__':
    from workflow_context import skill_requests
    binary = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT/'src/Orux.AI/bin/Debug/net11.0/Orux.AI'
    exercise(binary)
    skill_requests(prepare, binary=binary)
