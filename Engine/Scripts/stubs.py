# Generate python stubs for this Revit version API.

import clr
import os
from PythonStubs import PythonStubsBuilder

stubs_folder = os.path.expanduser("~") + r"\OneDrive\RevitAPI\stubs"

for assm in clr.References:
    try:
        stubs_path = PythonStubsBuilder.BuildAssemblyStubs(
            assm.Location, destPath=stubs_folder
        )
        print('Generated stubs for %s -> %s' % (assm, stubs_path))
    except Exception as sgEx:
        print('Failed to generate stubs for %s' % (assm))

for fold in [x[0] for x in os.walk(stubs_folder)]:
    file_nm = fold + r"\__init__.pyi"
    if not (os.path.exists(file_nm)) and not (os.path.exists(fold + r"\__init__.py")):
        with open(file_nm, 'w') as fp:
            fp.close()
