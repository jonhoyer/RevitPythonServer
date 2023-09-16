# coding=utf-8

if file is None:
    file = sys.stderr
try:
    etype, value, tb = sys.exc_info()
    print_exception(etype, value, tb, limit, file)
finally:
    etype = value = tb = None