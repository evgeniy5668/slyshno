#pragma once
#include <stdint.h>
#include <stdio.h>
#include <string.h>

// Physical ANSI key codes keep working after switching between Russian and English.
enum { PanelCmd=256, PanelShift=512, PanelOption=2048, PanelCtrl=4096,
       PanelMask=PanelCmd|PanelShift|PanelOption|PanelCtrl, DefaultPanelKey=15 };
static char panelLetter(unsigned code){
    static const char keys[]="ASDFHGZXCV BQWERYT123465 97 80 OU IP LJ K    NM";
    // Slots for punctuation and non-letter keys are intentionally empty.
    return code<sizeof(keys)-1 && keys[code]!=' '?keys[code]:0;
}
static unsigned panelModifiers(unsigned long flags){
    return ((flags&(1UL<<17))?PanelShift:0) | ((flags&(1UL<<18))?PanelCtrl:0) |
           ((flags&(1UL<<19))?PanelOption:0) | ((flags&(1UL<<20))?PanelCmd:0);
}
static int validPanelKey(unsigned key,unsigned mods){
    return panelLetter(key) && !(mods&~PanelMask) && (mods&(PanelCmd|PanelCtrl)) && (mods&(mods-1));
}
static int parsePanelKey(const char *text,unsigned *key,unsigned *mods){
    unsigned k,m;char tail;
    if(!text || strlen(text)>8 || strspn(text,"0123456789:")!=strlen(text) || sscanf(text,"%u:%u%c",&k,&m,&tail)!=2 || !validPanelKey(k,m))return 0;
    *key=k;*mods=m;return 1;
}
