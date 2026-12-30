// SofaCoop: a DLL that brings xinput1_4.dll along through its import table, as input plugins of some games do.
#include <windows.h>
#include <xinput.h>

extern "C" DWORD WINAPI PluginGetState(DWORD user, XINPUT_STATE* state) { return XInputGetState(user, state); }
