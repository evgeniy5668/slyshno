#pragma once
// Three decimal components. A negative result is never an installable release.
static long long releaseNumber(const char *p){
    if(!p)return -1;
    long long value=0;
    for(int i=0;i<3;i++){
        if(*p<'0'||*p>'9')return -1;
        int n=0;
        while(*p>='0'&&*p<='9'){
            n=n*10+(*p++-'0');
            if(n>65535)return -1;
        }
        value=value*65536+n;
        if(i<2 && *p++!='.')return -1;
    }
    return *p?-1:value;
}
