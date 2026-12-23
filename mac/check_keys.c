#include "PanelKeys.h"
#include <assert.h>

int main(void){
    const unsigned codes[]={0,11,8,2,14,3,5,4,34,38,40,37,46,45,31,35,12,15,1,17,32,9,13,7,16,6,
                            29,18,19,20,21,23,22,26,28,25};
    const char *names="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    unsigned k=0,m=0,total=0;
    for(unsigned key=0;key<128;key++){
        char expected=0;
        for(int i=0;i<36;i++)if(codes[i]==key)expected=names[i];
        assert(panelLetter(key)==expected);
        for(unsigned flags=0;flags<16;flags++){
            unsigned mods=panelModifiers((flags<<17)|(1UL<<16));
            unsigned wanted=((flags&1)?512:0)|((flags&2)?4096:0)|((flags&4)?2048:0)|((flags&8)?256:0);
            assert(mods==wanted);
            int allow=expected && (flags&10) && flags!=2 && flags!=8;
            assert(!!validPanelKey(key,mods)==allow);
            char saved[24];snprintf(saved,sizeof(saved),"%u:%u",key,mods);
            assert(parsePanelKey(saved,&k,&m)==allow);
            if(allow){assert(k==key && m==mods);total++;}
        }
    }
    assert(total==360);
    assert(parsePanelKey("15:768",&k,&m) && panelLetter(k)=='R' && m==(PanelCmd|PanelShift));
    const char *bad[]={"off","-1:768","15:0","15:768:","15:768x","15: 768","15:769","53:768","","1:123456789",NULL};
    for(size_t i=0;i<sizeof(bad)/sizeof(*bad);i++){
        assert(!parsePanelKey(bad[i],&k,&m));
        assert(k==DefaultPanelKey && m==768);
    }
    puts("PASS 2048 physical key/modifier combinations, 360 valid, persistence and invalid input");
}
