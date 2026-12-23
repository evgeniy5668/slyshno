#include "Audio.h"
#include "Integrity.h"
#include <assert.h>

static void markers(void){
    assert(frameCount("1",1)==1);
    assert(frameCount("9676800000",10)==MAX_SAMPLES);
    assert(!frameCount("9676800001",10));
    assert(!frameCount("00000000001",11));
    assert(!frameCount("00",2));
    assert(!frameCount("24\0a",4));
    assert(!frameCount("15x",3));
    assert(!frameCount(" 8",2));
    assert(!frameCount("-1",2));
    assert(recoveryLength(7,4)==3);
    assert(recoveryLength(0,8)==4);
    assert(recoveryLength(4,8)==4);
    assert(!recoveryLength(-1,4));
    assert(!recoveryLength(4,-1));
    assert(recoveryLength(MAX_SAMPLES*2,0)==MAX_SAMPLES);
    assert(!recoveryLength(0,MAX_SAMPLES*2+2));
}
static void recovery(void){
    FILE *f=tmpfile();assert(f);
    int16_t source[]={-1234,17,321,42},out[4]={1,1,1,1};
    assert(fwrite(source,1,7,f)==7);
    rewind(f);
    int64_t left=3;
    assert(readFrames(f,out,2,&left) && left==1 && out[0]==-1234 && out[1]==17);
    assert(readFrames(f,out,4,&left) && !left && out[0]==321 && !out[1] && !out[2] && !out[3]);
    assert(ftell(f)==6);
    assert(readFrames(NULL,out,4,&left) && !out[0]);
    left=2;
    assert(!readFrames(f,out,2,&left));
    assert(fseek(f,0,SEEK_END)==0 && ftell(f)==7);
    fclose(f);
}
static void audio(void){
    Input in={0};
    float src[480];
    for(int i=0;i<480;i++)src[i]=.5f;
    assert(!audioBlock(&in,src,1,7999,0));
    assert(!audioBlock(&in,src,1,384001,0));
    assert(!audioBlock(&in,src,0,16000,0));
    in.file=tmpfile();assert(in.file);
    assert(audioBlock(&in,src,480,48000,0) && in.cursor==160 && in.peak==.5f);
    assert(audioBlock(&in,src,480,48000,0) && in.cursor==160);
    assert(audioBlock(&in,src,480,48000,239) && in.cursor==320);
    memset(src,0,sizeof(src));src[3]=NAN;
    assert(audioBlock(&in,src,480,48000,400) && in.cursor==560);
    assert(ftell(in.file)==1120);
    rewind(in.file);
    for(int i=0;i<560;i++){
        int16_t v=0;
        assert(fread(&v,2,1,in.file)==1);
        if(i>40 && i<320)assert(abs((int)v-16384)<=1);
        if(i>=320)assert(v==0);
    }
    fclose(in.file);
    Input probe={0};
    assert(audioBlock(&probe,src,441,44100,0) && probe.cursor==160 && probe.peak==0);
    assert(audioBlock(&probe,src,80,8000,160) && probe.cursor==320);
}
int main(void){
    markers();recovery();audio();
    puts("PASS markers, read-only recovery, silence, overlap, gap, NaN and rate changes");
}
