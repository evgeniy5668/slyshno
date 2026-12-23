#pragma once
#include "../shared/Progress.h"
#include "Integrity.h"
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
#include <sherpa-onnx/c-api/c-api.h>

enum { Rate=16000, Frame=320, Window=22*16000 };
typedef struct { int64_t at; int channel; char *words; } Line;
typedef struct { Line *items; int count,capacity; } Lines;
static void releaseLines(Lines *list) {
    for(int i=0;i<list->count;i++)free(list->items[i].words);
    free(list->items);*list=(Lines){0};
}
static int compareLine(const void *a,const void *b) {
    const Line *x=a,*y=b;
    return x->at==y->at?x->channel-y->channel:(x->at<y->at?-1:1);
}
static const SherpaOnnxOfflineRecognizer *modelOpen(void) {
    SherpaOnnxOfflineRecognizerConfig config={0};
    config.feat_config.sample_rate=Rate;
    config.feat_config.feature_dim=64;
    config.model_config.nemo_ctc.model="model.int8.onnx";
    config.model_config.tokens="tokens.txt";
    config.model_config.num_threads=3;
    config.model_config.provider="cpu";
    config.decoding_method="greedy_search";
    return SherpaOnnxCreateOfflineRecognizer(&config);
}
static int addLine(Lines *list,int channel,int64_t at,const char *text){
    if(!text)return 0;
    int good=0;
    for(const unsigned char *p=(const unsigned char *)text; *p; ++p)
        if(*p==0xd0 || *p==0xd1 || (*p>='0'&&*p<='9') || (*p>='A'&&*p<='Z') || (*p>='a'&&*p<='z'))good=1;
    if(!good)return 1;
    if(list->capacity<=list->count){
        int cap=list->capacity+64;
        void *items=realloc(list->items,cap*sizeof(Line));
        if(!items)return 0;
        list->items=items;list->capacity=cap;
    }
    char *copy=malloc(strlen(text)+1);
    if(!copy)return 0;
    memcpy(copy,text,strlen(text)+1);
    for(char *p=copy;*p;p++)if(*p=='\r'||*p=='\n')*p=' ';
    list->items[list->count++]=(Line){at,channel,copy};
    return 1;
}
static int orderFloat(const void *a,const void *b) {
    float x=*(const float*)a,y=*(const float*)b;
    return (x>y)-(x<y);
}
// The caller supplies one channel of little-endian PCM16. RAM use is bounded by one window.
static int transcribe(FILE *file,int64_t length,int64_t remaining,int channel,const SherpaOnnxOfflineRecognizer *model,Lines *lines,void (*progress)(int)){
    if(length<=0 || length>MAX_SAMPLES || remaining<0 || remaining>length || channel<0 || channel>1)return 0;
    int16_t *raw=malloc(Window*sizeof(*raw));
    float *pcm=malloc(Window*sizeof(float));
    int good=raw && pcm;
    int n=0;
    int64_t offset=0;
    while(good && offset<length){
        int total=length-offset>Window?Window:(int)(length-offset);
        int need=total-n;
        if(!readFrames(file,raw,need,&remaining)){good=0;break;}
        for(int i=0;i<need;i++)pcm[n+i]=raw[i]/32768.f;
        n=total;
        float power[Window/Frame],sorted[Window/Frame];
        int nf=(n+Frame-1)/Frame;
        for(int i=0;i<nf;i++){
            double sum=0;
            for(int j=i*Frame;j<(i+1)*Frame && j<n;j++)sum+=pcm[j]*pcm[j];
            power[i]=sorted[i]=(float)sqrt(sum/Frame);
        }
        qsort(sorted,nf,sizeof(float),orderFloat);
        float threshold=fminf(.005f,fmaxf(.00045f,sorted[nf/10]*2));
        int first=-1,last=-1,cut=n;
        for(int i=0;i<nf;i++){
            if(power[i]<=threshold)continue;
            if(first<0)first=i;
            if(last>=0 && i-last>=32){cut=(last+15)*Frame;break;}
            last=i;
        }
        if(first>=0){
            // Refill after long leading silence rather than splitting a short utterance at the window edge.
            if(cut==Window && offset+n<length && first>=25){
                cut=(first-12)*Frame;
            }else if(cut==Window && offset+n<length && last<nf-16){
                cut=(last+15)*Frame;
            }else if(cut==Window && offset+n<length){
                float best=1e9f;
                for(int i=800;i<nf-5;i++){
                    float sum=0;for(int j=i-3;j<i+3;j++)sum+=power[j];
                    if(sum<best){best=sum;cut=i*Frame;}
                }
            }
            int start=first>12?(first-12)*Frame:0;
            if(cut-start>1600){
                const SherpaOnnxOfflineStream *stream=SherpaOnnxCreateOfflineStream(model);
                if(!stream){good=0;break;}
                SherpaOnnxAcceptWaveformOffline(stream,Rate,pcm+start,cut-start);
                SherpaOnnxDecodeOfflineStream(model,stream);
                const SherpaOnnxOfflineRecognizerResult *result=SherpaOnnxGetOfflineStreamResult(stream);
                good=result && addLine(lines,channel,offset+first*Frame,result->text);
                if(result)SherpaOnnxDestroyOfflineRecognizerResult(result);
                SherpaOnnxDestroyOfflineStream(stream);
            }
        }
        offset+=cut;n-=cut;
        memmove(pcm,pcm+cut,n*sizeof(float));
        if(progress)progress(speechProgress(channel,offset,length));
    }
    free(raw);free(pcm);
    return good && offset==length && !remaining && (!file || !ferror(file));
}
