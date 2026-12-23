#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <assert.h>
#include <stdio.h>
typedef struct {uint32_t mNumberChannels,mDataByteSize;void *mData;} AudioBuffer;
typedef struct {uint32_t mNumberBuffers;AudioBuffer mBuffers[1];} AudioBufferList;
typedef struct {const void *bytes;size_t len;int ready,fail;} Sample;
typedef Sample *CMSampleBufferRef,*CMBlockBufferRef;
static int CMSampleBufferDataIsReady(Sample *s){return s->ready;}
static Sample *CMSampleBufferGetDataBuffer(Sample *s){return s;}
static size_t CMBlockBufferGetDataLength(Sample *s){return s->len;}
static int CMBlockBufferCopyDataBytes(Sample *s,size_t off,size_t size,void *dst){
    assert(off==0 && size==s->len);memcpy(dst,s->bytes,size);return 0;
}
static int CMSampleBufferCopyPCMDataIntoAudioBufferList(Sample *s,int start,int count,AudioBufferList *list){
    if(s->fail==2){list->mBuffers[0].mDataByteSize=0;return 0;}
    if(s->fail==3){list->mNumberBuffers=0;return 0;}
    if(s->fail)return -12730;
    assert(!start && count==2);
    size_t read=0;
    for(unsigned i=0;i<list->mNumberBuffers;i++){
        AudioBuffer b;
        memcpy(&b,(char*)&list->mBuffers[0]+sizeof(b)*i,sizeof(b));
        assert(b.mNumberChannels==2/list->mNumberBuffers);
        assert(read+b.mDataByteSize<=s->len);
        memcpy(b.mData,(char*)s->bytes+read,b.mDataByteSize);
        read+=b.mDataByteSize;
    }
    assert(read==s->len);return 0;
}
#include "PCM.h"
int main(void){
    PCMStorage storage={0};
    float stereo[]={1,.5f,-.5f,.5f},mono[2];
    Sample sample={stereo,sizeof(stereo),1,0};
    assert(!copyPCM(&storage,&sample,2,2,4,4,1));
    downmix(storage.bytes,2,2,1,1,32,0,2,mono);
    assert(mono[0]==.25f && mono[1]==.5f);
    int16_t pcm[]={16384,0,-8192,8192};
    Sample other={pcm,sizeof(pcm),1,0};
    for(int fail=0;fail<=1;fail++){
        other.fail=fail;
        memset(storage.bytes,0,storage.capacity);
        assert(!copyPCM(&storage,&other,2,2,2,4,0));
        assert(storage.fallbackCode==(fail?-12730:0));
        downmix(storage.bytes,2,2,0,0,16,0,2,mono);
        assert(mono[0]==.25f && mono[1]==0);
    }
    other.fail=2;assert(copyPCM(&storage,&other,2,2,2,4,0)==-4);
    other.fail=3;assert(copyPCM(&storage,&other,2,2,2,4,0)==-4);
    other.fail=1;
    other.len--;
    assert(copyPCM(&storage,&other,2,2,2,4,0)==-12730);
    other.ready=0;
    assert(copyPCM(&storage,&other,2,2,2,4,0)==-2);
    assert(copyPCM(&storage,&other,2,33,2,66,0)==-1);
    assert(copyPCM(&storage,&other,2,2,2,8,0)==-1);
    assert(!gapTooLong(&storage,0,48000,48000,1));
    assert(!gapTooLong(&storage,1,48000,48000,1));
    assert(!gapTooLong(&storage,0,480,48000,0));
    assert(!gapTooLong(&storage,0,48000,48000,1));
    assert(gapTooLong(&storage,1,48000,48000,1));
    assert(gapTooLong(&storage,0,48000,48000,1));
    assert(copyPCM(&storage,NULL,2,2,2,4,0)==-1);
    assert(copyPCM(&storage,&other,0,2,2,4,0)==-1);
    assert(copyPCM(&storage,&other,384001,2,2,4,0)==-1);
    assert(copyPCM(&storage,&other,2,0,2,4,0)==-1);
    assert(copyPCM(&storage,&other,2,2,3,6,0)==-1);
    assert(copyPCM(&storage,&other,2,2,4,8,1)==-1);
    assert(!gapTooLong(&storage,1,1,44100,0));
    assert(!gapTooLong(&storage,1,88199,44100,1));
    assert(gapTooLong(&storage,1,2,44100,1));
    int32_t signedPCM[]={0,1073741824,-1073741824};
    downmix(signedPCM,3,1,0,0,32,1,2,mono);
    assert(mono[0]==.5f && mono[1]==-.5f);
    free(storage.bytes);
    puts("PASS planar, interleaved, fallback, truncated, not ready, invalid layout, independent gaps and recovery");
}
