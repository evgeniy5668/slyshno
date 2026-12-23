#import "Bridge.h"
#import "PCM.h"
#include <stdio.h>

// Run only in a child process. No screen, audio device or permission is involved.
static int probePCM(int planar){
    float samples[960];
    for(int i=0;i<480;i++){
        samples[planar?i:2*i]=.75f;
        samples[planar?480+i:2*i+1]=-.25f;
    }
    unsigned stride=planar?4:8;
    AudioStreamBasicDescription fmt={48000,0x6c70636d,1u|8u|(planar?32u:0),stride,1,stride,2,32,0};
    CMFormatDescriptionRef desc=NULL;
    CMBlockBufferRef raw=NULL;
    CMSampleBufferRef sample=NULL;
    PCMStorage storage={0};
    int code=CMAudioFormatDescriptionCreate(NULL,&fmt,0,NULL,0,NULL,NULL,&desc);
    if(!code)code=CMBlockBufferCreateWithMemoryBlock(NULL,samples,sizeof(samples),kCFAllocatorNull,
                                                    NULL,0,sizeof(samples),0,&raw);
    if(!code)code=CMAudioSampleBufferCreateReadyWithPacketDescriptions(NULL,raw,desc,480,CMTimeMake(0,48000),NULL,&sample);
    if(!code)code=copyPCM(&storage,sample,480,2,4,stride,planar);
    if(!code){
        float output[480];
        downmix(storage.bytes,480,2,planar,1,32,0,480,output);
        for(int i=0;i<480;i++)if(output[i]!=.25f){code=-5;break;}
    }
    free(storage.bytes);
    if(sample)CFRelease(sample);
    if(raw)CFRelease(raw);
    if(desc)CFRelease(desc);
    return code;
}
static int checkCoreMedia(void){
    int code=probePCM(0);
    if(!code)code=probePCM(1);
    if(code)fprintf(stderr,"Core Media PCM: %d\n",code);
    return code;
}
