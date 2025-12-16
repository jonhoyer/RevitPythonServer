import pydevd_pycharm
import sys
pydevd_pycharm.stoptrace()
sys.settrace(None)