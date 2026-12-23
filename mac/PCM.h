#pragma once
#include <stdlib.h>
#include <stdint.h>

// Used only on the serial audio queue. Core Media copies into caller-owned memory.
typedef struct {
    void *bytes;
    size_t capacity;
    double missed[2];
    int32_t fallbackCode;
} PCMStorage;

static int gapTooLong(PCMStorage *storage,int channel,int frames,int rate,int error){
    if(!error)storage->missed[channel]=0;
    else storage->missed[channel]+=(double)frames/rate;
    return storage->missed[channel]>=2;
}

static int32_t copyPCM(PCMStorage *storage,CMSampleBufferRef sample,int count,
                       unsigned nc,unsigned width,unsigned stride,int planar){
    storage->fallbackCode=0;
    if(!sample || !nc || nc>32 || count<1 || count>384000 || (width!=2 && width!=4) ||
       stride!=width*(planar?1:nc))return -1;
    if(!CMSampleBufferDataIsReady(sample))return -2;
    size_t bytes=(size_t)count*nc*width;
    if(bytes>storage->capacity){
        void *ptr=realloc(storage->bytes,bytes);
        if(!ptr)return -3;
        storage->bytes=ptr;storage->capacity=bytes;
    }
    struct {AudioBufferList list;AudioBuffer extra[31];} audio={0};
    unsigned planes=planar?nc:1;
    audio.list.mNumberBuffers=planes;
    for(unsigned i=0;i<planes;i++){
        AudioBuffer *block=i?&audio.extra[i-1]:&audio.list.mBuffers[0];
        block->mNumberChannels=nc/planes;
        block->mDataByteSize=(uint32_t)(bytes/planes);
        block->mData=(char*)storage->bytes+i*(bytes/planes);
    }
    int32_t code=CMSampleBufferCopyPCMDataIntoAudioBufferList(sample,0,count,&audio.list);
    if(!code){
        if(audio.list.mNumberBuffers!=planes)return -4;
        for(unsigned i=0;i<planes;i++){
            const AudioBuffer *block=i?&audio.extra[i-1]:&audio.list.mBuffers[0];
            if(block->mDataByteSize!=bytes/planes || block->mNumberChannels!=nc/planes ||
               block->mData!=(char*)storage->bytes+i*(bytes/planes))return -4;
        }
        return 0;
    }
    // Accept a raw fallback only for exact packed layouts, never a partial payload.
    storage->fallbackCode=code;
    CMBlockBufferRef raw=CMSampleBufferGetDataBuffer(sample);
    if(!raw || CMBlockBufferGetDataLength(raw)!=bytes)return code;
    return CMBlockBufferCopyDataBytes(raw,0,bytes,storage->bytes);
}

static void downmix(const void *src,int count,int nc,int planar,int fp,int bits,
                    int offset,int n,float *mono){
    for(int i=0;i<n;i++){
        float sum=0;
        for(int c=0;c<nc;c++){
            int j=planar?c*count+offset+i:(offset+i)*nc+c;
            sum+=fp?((const float*)src)[j]:bits==16?((const int16_t*)src)[j]/32768.f:((const int32_t*)src)[j]/2147483648.f;
        }
        mono[i]=sum/nc;
    }
}
