# coding=utf-8

import pydevd_pycharm

pydevd_pycharm.settrace(
    'localhost',
    port=9001,
    stdoutToServer=True,
    stderrToServer=True,
    suspend=False
)
