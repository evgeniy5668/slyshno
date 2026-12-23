// Each channel contributes 49 steps. The UI reserves 100 for verified output.
#include "Progress.h"

int speechProgress(int channel, long long consumed, long long length) {
    constexpr long long maxSamples = 16000LL * 86400 * 7;
    if (channel < 0 || channel > 1 || length <= 0 || length > maxSamples ||
        consumed < 0 || consumed > length) return -1;
    return 1 + 49 * channel + int(48 * consumed / length);
}
