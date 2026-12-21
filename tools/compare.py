"""Compare two builds made using the same compiler and options."""
import struct
from pathlib import Path
import sys
def normalize(path):
    data=bytearray(path.read_bytes())
    pe=struct.unpack_from('<I',data,60)[0]
    if data[pe:pe+4]!=b'PE\0\0':raise ValueError('Missing PE header')
    metadata=data.index(b'BSJB')
    table=data.index(b'#GUID\0',metadata)
    offset,size=struct.unpack_from('<II',data,table-8)
    if size!=16 or metadata+offset+size>len(data):raise ValueError('Unexpected GUID table')
    data[pe+8:pe+12]=bytes(4)
    data[metadata+offset:metadata+offset+size]=bytes(16)
    return data
release=Path(sys.argv[2])
built=Path(sys.argv[1])
for original,new in [('Studio.exe','Studio.exe'),('Tests.exe','Tests.exe')]:
    if normalize(release/original)!=normalize(built/new):
        raise SystemExit('Mismatch: '+original)
    print('PASS excluding PE timestamp and module GUID:',original)
