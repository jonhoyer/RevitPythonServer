# coding=utf-8

import traceback

try:
    import main
    raise Exception()
    print("Startup complete!")
    main.__ready__ = True
except:
    traceback.print_exc()
