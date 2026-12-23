#pragma once
// 0 = initialization, 1..49 = output, 50..98 = microphone,
// 99 = publishing. Only the parent can confirm 100 after the worker exits.
#ifdef __cplusplus
extern "C"
#endif
int speechProgress(int channel, long long consumed, long long length);
