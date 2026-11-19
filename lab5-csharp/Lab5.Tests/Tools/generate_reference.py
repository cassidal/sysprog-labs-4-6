"""Regenerate fixtures from the adjacent original Java lab4 (JDK 17+, Python 3)."""
import base64
import json
import random
import re
import subprocess
import tempfile
import textwrap
from pathlib import Path

here = Path(__file__).resolve().parent
java = here.parents[3] / 'assembler/lab5/src/main/java'
cases = []
def add(name, source, load=None, table=None):
    cases.append((name, source, load, table))
def program(*lines):
    return '\n'.join(lines)
def body(line):
    return program('P START 100', line, 'END')

samples = (java / 'sysprog/app/Samples.java').read_text()
for name, source in re.findall(r'public static final String (\w+) = """\n(.*?)""";', samples, re.S):
    add(name, textwrap.dedent(source).rstrip() + '\n')
    if name in ('DEFAULT_SAMPLE', 'FORWARD_REFERENCES_SAMPLE'):
        add(name + ' load override', textwrap.dedent(source), '2000')

for name, source in {
    'empty': '', 'blank': '\n\t \r\n', 'no start': 'RET\nP START 100\nEND',
    'no name': 'START 100\nRET\nEND', 'no address': 'P START\nRET\nEND',
    'zero start': 'P START 0\nRET\nEND', 'invalid start': 'P START XYZ\nRET\nEND',
    'big start': 'P START 1000000\nRET\nEND', 'empty program': 'P START 100\nEND',
    'repeated start': 'P START 100\nQ START 200\nEND',
    'extra end operand': 'P START 100\nRET\nEND 100 101',
    'label before end': 'P START 100\nRET\nL END',
    'entry label': 'P START 100\nRET\nL RET\nEND L',
    'entry hex': 'P START 100\nRET\nRET\nEND 101',
    'entry out of range': 'P START 100\nRET\nEND 101',
    'entry missing': 'P START 100\nRET\nEND MISSING',
    'entry pending': 'P START 100\nJMP L\nEND L',
    'entry invalid': 'P START 100\nRET\nEND [L]',
    'backward': 'P START 100\nL RET\nJMP L\nEND',
    'self reference': 'P START 100\nL JMP L\nEND',
    'case insensitive': 'p start aBc\nl ret\njmp l\nend L',
    'last byte': 'P START FFFFFF\nRET\nEND',
    'overflow': 'P START FFFFFE\nJMP 0\nEND',
    'tabs and blanks': '\r\nP\tSTART 100\r\n  \r\nBYTE C"hello world"\n\tRET\nEND\n',
}.items(): add(name, source)

for line in ['RET 1', 'ADD', 'ADD R1', 'ADD R1 R2 R3', 'ADD R1 2', 'ADD R0 R2',
             'ADD r16 r1', 'ADD R1 R16', 'INT 0', 'INT 255', 'INT 256', 'INT -1',
             'JMP', 'JMP 0', 'JMP 16777215', 'JMP 16777216', 'JMP R1', 'JMP JMP',
             'JMP START', 'JMP VERYLONGLABEL', 'JMP [L]', 'JMP +1', 'JMP 0x10',
             'WORD 0', 'WORD 16777215', 'WORD 16777216', 'WORD -1', 'WORD abc',
             'BYTE 0', 'BYTE 255', 'BYTE 256', 'BYTE -1', 'BYTE C""', 'BYTE C"Привет"',
             'BYTE c"hello world"', 'BYTE C"say "hi""', 'BYTE C"a\tb"',
             'BYTE X"00ff"', 'BYTE x"0f"', 'BYTE X""', 'BYTE X"F"', 'BYTE X"GG"',
             'BYTE C"unfinished', 'RESB 0', 'RESB 255', 'RESB 256', 'RESW 85', 'RESW 86',
             'R1 WORD 1', 'LONG_LABEL1 WORD 1', '1L WORD 1', 'L extra RET', '*RET',
             'UNKNOWN 0', 'L UNKNOWN 0', 'L RET 0 1 2', 'BYTE C"' + 'a'*255 + '"',
             'BYTE C"' + 'a'*256 + '"', 'WORD ' + '9'*80, 'WORD ' + '0'*80 + '42']:
    add('instruction: ' + line[:65], body(line))
for load in ['0', 'XYZ', '1000000', ' FFFFFF ', '  ', '00000000100', 'F'*80]:
    add('load: ' + load[:20], body('RET'), load)
add('load without START operand', 'P START\nRET\nEND', '200')
add('load overrides invalid operand', 'P START XYZ\nRET\nEND', '200')
for table in ['', 'JMP 01', 'JMP 01 4 5', 'JMP ZZ 4', 'JMP 01 X', '1JMP 01 4',
              'JM-P 01 4', 'ПРЫГ 01 4', 'JMP 40 4', 'JMP FF 4', 'JMP 1 0', 'JMP 1 3',
              'JMP 1 5', 'JMP 01 4\njmp 02 4', 'JMP 01 4\nGO 01 4',
              'START 1 4', 'end 1 4', 'WORD 1 4', 'R1 1 4', 'r16 1 4',
              'JMP 3F 4', 'JMP 0001 0004', 'JMP ' + 'F'*80 + ' 4']:
    add('table: ' + table[:50], body('JMP 0'), table=table)
add('custom table', 'P START 100\nL GO L\nSTOP\nEND', table='GO 3F 4\nSTOP 0 1')

rng = random.Random(4)
for i in range(100):
    labels = ['L'+str(j) for j in range(rng.randint(2, 12))]
    lines = ['PROG START ' + format(rng.randint(1, 0x100000), 'X')]
    for label in labels:
        instruction = rng.choice([
            'JMP ' + rng.choice(labels), 'CALL ' + rng.choice(labels),
            'LOADR1 ' + rng.choice(labels), 'SAVER1 ' + rng.choice(labels),
            'WORD ' + str(rng.randint(0, 0xffffff)), 'BYTE X"aB00"',
            'BYTE C"a b"', 'RESW ' + str(rng.randint(1, 85)),
            'ADD R' + str(rng.randint(1, 16)) + ' R' + str(rng.randint(1, 16)),
            'INT ' + str(rng.randint(0, 255)), 'RET'])
        lines.append(label + ' ' + instruction)
    lines.append('END ' + rng.choice(labels))
    add('generated ' + str(i), program(*lines))

# Exercise programs and invalid declarations from the original JUnit suite as well.
for test in (java.parents[1] / 'test/java').rglob('*.java'):
    for literal in re.findall(r'"(?:[^"\\]|\\.)*"', test.read_text()):
        try: value = json.loads(literal)
        except ValueError: continue
        if 'START' in value and '\n' in value:
            add('JUnit ' + test.stem + ' ' + str(len(cases)), value)
# The older common boundary cases used 100 as their load address.
cases = [(name, source if name.endswith('_SAMPLE') or name.startswith('JUnit') else re.sub(r'(START) 100(?=\n|\r|$)', r'\1 0', source), None, table)
         for name, source, load, table in cases]
cases = [(name, re.sub(r'START [0-9A-F]+', 'START 0', source) if name.startswith('generated ') else source, load, table) for name, source, load, table in cases]
add('relative forward/backward', 'P START\n JMP L\n JMP [L]\nL RET\n JMP [L]\n END')
add('immediates in every mode', 'P START\n JMP 16\n ADD R1 R2\n INT 5\n END')
# All modes must preserve their own success/error behaviour and relocation records.
cases = [(*case, mode) for case in cases for mode in ['MIXED', 'DIRECT_ONLY', 'RELATIVE_ONLY']]

with tempfile.TemporaryDirectory(prefix='lab4-reference-') as temp:
    temp = Path(temp)
    data = temp / 'cases.tsv'
    data.write_text('\n'.join('\t'.join('-' if field is None else base64.b64encode(field.encode()).decode()
                                       for field in case) for case in cases))
    sources = sorted((java/'sysprog/shared').rglob('*.java'))
    subprocess.run(['javac', '-encoding', 'UTF-8', '-d', str(temp), *map(str, sources), str(here/'Reference.java')], check=True)
    output = here.parent / 'Fixtures/java-reference.json'
    subprocess.run(['java', '-cp', str(temp), 'Reference', str(data), str(output)], check=True)
    count = sum(len(c['States']) for c in json.loads(output.read_text()))
    print(f'Generated {len(cases)} cases, {count} states from original Java implementation.')
