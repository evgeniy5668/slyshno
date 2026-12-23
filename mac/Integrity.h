#pragma once
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#define MAX_SAMPLES (16000LL * 86400 * 7)

// The ready marker contains only an unsigned decimal frame count.
static int64_t frameCount(const char *text,size_t length){
    if(!text || !length || length>10)return 0;
    int64_t value=0;
    for(size_t i=0;i<length;i++){
        if(text[i]<'0' || text[i]>'9')return 0;
        value=value*10+(text[i]-'0');
    }
    return value<=MAX_SAMPLES?value:0;
}

static int64_t recoveryLength(int64_t first,int64_t second){
    if(first<0 || second<0)return 0;
    int64_t frames=(first>second?first:second)/2;
    return frames<=MAX_SAMPLES?frames:0;
}

// A partial track can be shorter. Never resize either original on recovery.
static int readFrames(FILE *file,int16_t *raw,int need,int64_t *remaining){
    if(need<0 || *remaining<0)return 0;
    size_t take=*remaining<need?(size_t)*remaining:(size_t)need;
    if(take && (!file || fread(raw,sizeof(*raw),take,file)!=take))return 0;
    *remaining-=(int64_t)take;
    if(take<(size_t)need)memset(raw+take,0,((size_t)need-take)*sizeof(*raw));
    return 1;
}
