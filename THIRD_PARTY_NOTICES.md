# Third-Party Software Notices (`RevitPythonServer`)

`RevitPythonServer` (`RevitPythonServer.msi`, MIT License, Copyright (c) 2026 Jonas Hoyer) installs `RevitPythonServer.dll` into `%APPDATA%\Autodesk\Revit\Addins\{2022..2026}\RevitPythonServer\` along with the following redistributed open-source runtime components:

| Installed Path | Component & Version | Target Revit Versions | License |
| :--- | :--- | :--- | :--- |
| `python\*` | CPython `3.13.2` Windows x64 Embeddable Package (including OpenSSL 3.x, libffi, SQLite, zlib, bzip2, lzma, expat, Unicode data, and VC++ runtime redistributable `vcruntime140.dll` / `vcruntime140_1.dll`) | 2022–2026 | PSF License Version 2 & component notices (full file preserved verbatim at `python\LICENSE.txt`) |
| `python\Lib\site-packages\revit_rpc\*`, `python\Lib\site-packages\revit_wire\*` | `revit-rpc` `1.0.0` & `revit-wire` `1.0.0` (`revire`) | 2022–2026 | MIT License |
| `Python.Runtime.dll` | Python.NET (`pythonnet`) `3.1.0` | 2022–2026 | MIT License |
| `System.Reflection.Metadata.dll` | Microsoft `System.Reflection.Metadata` `10.0.2` | 2022–2026 | MIT License |
| `System.Collections.Immutable.dll` | Microsoft `System.Collections.Immutable` `10.0.2` | 2022–2026 | MIT License |
| `System.Memory.dll` | Microsoft `System.Memory` `4.6.3` | 2022–2024 (`net48`) | MIT License |
| `System.Buffers.dll` | Microsoft `System.Buffers` `4.6.1` | 2022–2024 (`net48`) | MIT License |
| `System.Numerics.Vectors.dll` | Microsoft `System.Numerics.Vectors` `4.6.1` | 2022–2024 (`net48`) | MIT License |
| `System.Runtime.CompilerServices.Unsafe.dll` | Microsoft `System.Runtime.CompilerServices.Unsafe` `6.1.2` | 2022–2024 (`net48`) | MIT License |

---

## 1. CPython 3.13.2 (`python\`)

Copyright (c) 2001-2025 Python Software Foundation; All Rights Reserved.

The complete Python Software Foundation License Version 2 and all bundled CPython third-party library notices (OpenSSL Apache-2.0, libffi MIT, SQLite Public Domain, bzip2, lzma, expat, zlib, mpdecimal, and Unicode data) are distributed verbatim alongside the runtime at `python\LICENSE.txt`.

1. This LICENSE AGREEMENT is between the Python Software Foundation ("PSF"), and the Individual or Organization ("Licensee") accessing and otherwise using Python 3.13.2 software in source or binary form and its associated documentation.
2. Subject to the terms and conditions of this License Agreement, PSF hereby grants Licensee a nonexclusive, royalty-free, world-wide license to reproduce, analyze, test, perform and/or display publicly, prepare derivative works, distribute, and otherwise use Python 3.13.2 alone or in any derivative version, provided, however, that PSF's License Agreement and PSF's notice of copyright, i.e., "Copyright (c) 2001-2025 Python Software Foundation; All Rights Reserved" are retained in Python 3.13.2 alone or in any derivative version prepared by Licensee.
3. In the event Licensee prepares a derivative work that is based on or incorporates Python 3.13.2 or any part thereof, and wants to make the derivative work available to others as provided herein, then Licensee hereby agrees to include in any such work a brief summary of the changes made to Python 3.13.2. *(Note: `RevitPythonServer` ships unmodified CPython 3.13.2 binaries, enables `Lib\site-packages` + `import site` in `python313._pth`, and bundles `revit-rpc` and `revit-wire` inside `Lib\site-packages`.)*
4. PSF is making Python 3.13.2 available to Licensee on an "AS IS" basis. PSF MAKES NO REPRESENTATIONS OR WARRANTIES, EXPRESS OR IMPLIED. BY WAY OF EXAMPLE, BUT NOT LIMITATION, PSF MAKES NO AND DISCLAIMS ANY REPRESENTATION OR WARRANTY OF MERCHANTABILITY OR FITNESS FOR ANY PARTICULAR PURPOSE OR THAT THE USE OF PYTHON 3.13.2 WILL NOT INFRINGE ANY THIRD PARTY RIGHTS.
5. PSF SHALL NOT BE LIABLE TO LICENSEE OR ANY OTHER USERS OF PYTHON 3.13.2 FOR ANY INCIDENTAL, SPECIAL, OR CONSEQUENTIAL DAMAGES OR LOSS AS A RESULT OF MODIFYING, DISTRIBUTING, OR OTHERWISE USING PYTHON 3.13.2, OR ANY DERIVATIVE THEREOF, EVEN IF ADVISED OF THE POSSIBILITY THEREOF.
6. This License Agreement will automatically terminate upon a material breach of its terms and conditions.
7. Nothing in this License Agreement shall be deemed to create any relationship of agency, partnership, or joint venture between PSF and Licensee. This License Agreement does not grant permission to use PSF trademarks or trade name in a trademark sense to endorse or promote products or services of Licensee, or any third party.
8. By copying, installing or otherwise using Python 3.13.2, Licensee agrees to be bound by the terms and conditions of this License Agreement.

---

## 2. Python.NET (`pythonnet` 3.1.0 — `Python.Runtime.dll`)

MIT License

Copyright (c) 2006-2024 the contributors of the Python.NET project

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

---

## 3. Microsoft .NET Libraries

Applies to:
* `System.Reflection.Metadata` `10.0.2` (`System.Reflection.Metadata.dll`)
* `System.Collections.Immutable` `10.0.2` (`System.Collections.Immutable.dll`)
* `System.Memory` `4.6.3` (`System.Memory.dll`)
* `System.Buffers` `4.6.1` (`System.Buffers.dll`)
* `System.Numerics.Vectors` `4.6.1` (`System.Numerics.Vectors.dll`)
* `System.Runtime.CompilerServices.Unsafe` `6.1.2` (`System.Runtime.CompilerServices.Unsafe.dll`)

The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors
© Microsoft Corporation. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

*(Additional third-party component attributions for .NET runtime libraries—including Unicode data and zlib-ng—apply as published in Microsoft's NuGet `THIRD-PARTY-NOTICES.TXT`.)*

---

## 4. `revit-rpc` & `revit-wire` 1.0.0 (`revire`)

MIT License

Copyright (c) 2026 Jonas Hoyer

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
