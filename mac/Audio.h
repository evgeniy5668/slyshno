#pragma once
#include <stdlib.h>
#include <stdint.h>
#include <math.h>
#include <stdio.h>
#include <string.h>

// The position of both channels is expressed in 16 kHz samples on a shared timeline.
typedef struct {
    FILE *file;
    int64_t cursor;
    float peak;
    double history[48],filter[128][48];
    int head,hz,phase;
} Input;
static void configure(Input *in,int hz){
    in->hz=hz;in->phase=in->head=0;
    memset(in->history,0,sizeof(in->history));
    double cutoff=fmin(0.94,14400.0/hz);
    for(int p=0;p<128;p++){
        double sum=0;
        for(int j=0;j<48;j++){
            double x=3.141592653589793*(j-23-p/128.);
            sum+=in->filter[p][j]=(x==0?cutoff:sin(cutoff*x)/x)*(.5+.5*cos(x/24));
        }
        for(int j=0;j<48;j++)in->filter[p][j]/=sum;
    }
}
static int pad(Input *in,int64_t to){
    static const int16_t silence[4096]={0};
    while(to>in->cursor){
        size_t n=to-in->cursor>4096?4096:(size_t)(to-in->cursor);
        if(in->file && fwrite(silence,2,n,in->file)!=n)return 0;
        in->cursor+=n;
    }
    return 1;
}
static int audioBlock(Input *in,const float *src,int count,int hz,int64_t at){
    if(hz<8000 || hz>384000 || count<1)return 0;
    if(in->hz!=hz)configure(in,hz);
    if(at-in->cursor>=80){
        // No filter tail from the previous signal after a missing interval.
        memset(in->history,0,sizeof(in->history));
        in->phase=0;
    }
    if(llabs(at-in->cursor)<80)at=in->cursor;
    if(!pad(in,at))return 0;
    int16_t block[1024];
    int used=0;
    for(int i=0;i<count;i++){
        float sample=isfinite(src[i])?src[i]:0;
        if(fabsf(sample)>in->peak)in->peak=fabsf(sample);
        in->history[in->head]=sample;
        in->phase+=16000;
        while(in->phase>=hz){
            in->phase-=hz;
            if(at++<in->cursor)continue;
            int p=in->phase*128/16000;
            double v=0;
            for(int j=0;j<48;j++)v+=in->history[(in->head+48-j)%48]*in->filter[p][j];
            block[used++]=(int16_t)fmax(-32768,fmin(32767,v*32768));
            in->cursor++;
            if(used==1024){
                if(in->file && fwrite(block,2,used,in->file)!=(size_t)used)return 0;
                used=0;
            }
        }
        in->head=(in->head+1)%48;
    }
    return !in->file || !used || fwrite(block,2,used,in->file)==(size_t)used;
}
