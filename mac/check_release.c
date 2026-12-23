#include <stdlib.h>
#include <assert.h>
#include "Release.h"

int main(void){
    assert(releaseNumber(NULL)<0);
    assert(releaseNumber("2.10.0")>releaseNumber("2.9.65535"));
    assert(releaseNumber("2.3.0")>releaseNumber("2.2.0"));
    assert(releaseNumber("3.0.0")>releaseNumber("2.65535.65535"));
    assert(releaseNumber("0.0.65535")==65535);
    const char *invalid[]={"","1","1.2","1.2.3.4","2..3","-1.0.0","1.2.3b","1.2.65536","1/2/3"};
    for(size_t i=0;i<sizeof(invalid)/sizeof(*invalid);i++)assert(releaseNumber(invalid[i])<0);
    return 0;
}
