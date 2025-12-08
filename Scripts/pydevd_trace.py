import pydevd_pycharm
pydevd_pycharm.stoptrace()
pydevd_pycharm.settrace(host= "localhost", port= 9001, stdoutToServer= True, stderrToServer= True, suspend= False)
