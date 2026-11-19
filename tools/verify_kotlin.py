"""Compare Kotlin snapshots against the original Java fixtures after `mvn package`."""
import base64
import json
import os
import subprocess
import tempfile
from pathlib import Path

root = Path(__file__).resolve().parent.parent
for lab in (4, 5, 6):
    tests = root / f'lab{lab}-csharp' / f'Lab{lab}.Tests'
    expected = json.loads((tests / 'Fixtures/java-reference.json').read_text())
    jar = root / f'lab{lab}-kotlin/target/lab{lab}-kotlin-1.0-jar-with-dependencies.jar'
    if not jar.exists():
        raise SystemExit(f'Build Kotlin project first: {jar.parent.parent}')
    with tempfile.TemporaryDirectory(prefix=f'lab{lab}-kotlin-reference-') as temp:
        temp = Path(temp)
        def encode(value):
            return '-' if value is None else base64.b64encode(value.encode()).decode()
        keys = ['Name', 'Source', 'Load', 'Table'] + (['Mode'] if lab >= 5 else [])
        (temp / 'cases.tsv').write_text('\n'.join('\t'.join(encode(case[key]) for key in keys) for case in expected))
        subprocess.run(['javac', '-encoding', 'UTF-8', '-cp', str(jar), '-d', str(temp), str(tests/'Tools/Reference.java')], check=True)
        subprocess.run(['java', '-cp', str(temp) + os.pathsep + str(jar), 'Reference', str(temp/'cases.tsv'), str(temp/'actual.json')], check=True)
        actual = json.loads((temp/'actual.json').read_text())
        assert len(actual) == len(expected)
        for index, (want, got) in enumerate(zip(expected, actual)):
            if want != got:
                print(f'Lab {lab}, case {index}: {want["Name"]}')
                for key in want:
                    if want[key] != got.get(key):
                        print('Mismatch:', key)
                        if key == 'States':
                            for step, (a, b) in enumerate(zip(want[key], got[key])):
                                if a != b:
                                    print('Step:', step, '\nJava:', a, '\nKotlin:', b)
                                    break
                        else:
                            print('Java:', want[key], '\nKotlin:', got.get(key))
                raise SystemExit(1)
        print(f'Lab {lab} Kotlin: {len(expected)} cases, {sum(len(c["States"]) for c in expected)} states match Java.')
