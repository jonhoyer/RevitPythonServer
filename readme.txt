***Notes***

When testing the following things occur

When running test before the debugger is connected they are very quick. After first debugger connection they slow down quite a bit 
but are in general still reasonabley fast

This is not true however when the debugger is connected before they run for the first time. If they are only run for the first
time after the debugger is connected (even though when its disconnected again before running them) there is massive overhead

This only seems to be true when the debugger is connected directly during project startup