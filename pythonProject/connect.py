import pydevd_pycharm
from suspend import suspend


def connect_func():
    pydevd_pycharm.settrace(
        'localhost',
        port=9001,
        stdoutToServer=True,
        stderrToServer=True,
        suspend=True,
    )
    exec_loop()


def exec_loop():
    idx = 0
    while ++idx < 5:
        try:
            suspend()
        except Exception as e:
            print(e)
