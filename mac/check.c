#include "Speech.h"
#include "Audio.h"
#include <assert.h>
static void checkAudio(int hz){
    Input channel={0};
    channel.file=tmpfile();assert(channel.file);
    for(int i=0;i<100;i++){
        float samples[480];
        for(int j=0;j<hz/100;j++)samples[j]=.5f*sin(2*3.14159265*440*(i*hz/100+j)/hz);
        assert(audioBlock(&channel,samples,hz/100,hz,i*160));
    }
    assert(channel.cursor==16000 && channel.peak>.49 && ftell(channel.file)==32000);
    assert(pad(&channel,32000));
    rewind(channel.file);
    int crossings=0;
    short last=0;
    for(int i=0;i<32000;i++){
        short v;assert(fread(&v,2,1,channel.file)==1);
        if(i>=16000)assert(v==0);
        if(i>=1600 && v>0 && last<=0)crossings++;
        last=v;
    }
    assert(crossings==396);
    fclose(channel.file);
}
static int lastValue,seen[100];
static void update(int value){
    assert(value>=lastValue && value>=1 && value<=98);
    seen[value]=1;lastValue=value;
}
static void checkLong(const SherpaOnnxOfflineRecognizer *r,FILE *source){
    static short wave[180640];
    assert(fseek(source,44,SEEK_SET)==0 && fread(wave,2,180640,source)==180640);
    Lines result={0};
    for(int ch=0;ch<2;ch++){
        FILE *f=tmpfile();assert(f);
        for(int i=0;i<90;i++)if(i%10==0 || i==89){
            assert(fseek(f,(i*60+2+ch)*32000,SEEK_SET)==0);
            assert(fwrite(wave,2,180640,f)==180640);
        }
        assert(fseek(f,90*60*32000-1,SEEK_SET)==0 && fputc(0,f)==0);
        rewind(f);
        assert(transcribe(f,90LL*60*Rate,90LL*60*Rate,ch,r,&result,update));
        fclose(f);
    }
    assert(result.count==20 && lastValue==98);
    for(int i=1;i<=98;i++)assert(seen[i]);
    for(int i=0;i<20;i++)assert(result.items[i].channel==i/10 && strstr(result.items[i].words,"лукоморья дуб"));
    releaseLines(&result);
    puts("PASS 90 minutes x 2, 20 speech samples, 1..98");
}
int main(int argc,char **argv){
    checkAudio(48000);checkAudio(44100);checkAudio(8000);
    puts("PASS 440 Hz, 48/44.1/8 kHz to 16 kHz, padding");
    assert(argc==2 || argc==3);
    FILE *f=fopen(argv[1],"rb");assert(f);
    unsigned char head[44];assert(fread(head,1,44,f)==44);
    assert(!memcmp(head,"RIFF",4)&&!memcmp(head+36,"data",4));
    int length=180640;
    const SherpaOnnxOfflineRecognizer *r=modelOpen();assert(r);
    Lines result={0};
    assert(transcribe(f,length,length,0,r,&result,NULL));
    assert(result.count && strstr(result.items[0].words,"лукоморья"));
    puts(result.items[0].words);
    rewind(f);
    assert(!transcribe(f,length+500000,length+500000,1,r,&result,NULL));
    releaseLines(&result);
    assert(fseek(f,44,SEEK_SET)==0);
    assert(transcribe(f,length+48000,length,1,r,&result,NULL));
    assert(result.count==1 && result.items[0].channel==1 && result.items[0].at>=0 && result.items[0].at<Rate);
    assert(strstr(result.items[0].words,"лукоморья дуб"));
    releaseLines(&result);
    assert(!addLine(&result,0,0,NULL));
    assert(addLine(&result,0,0,"...") && !result.count);
    assert(addLine(&result,1,16,"A\r\n9") && result.count==1 && !strcmp(result.items[0].words,"A  9"));
    releaseLines(&result);
    assert(transcribe(NULL,Rate,0,1,r,&result,NULL) && !result.count);
    if(argc==2)checkLong(r,f);
    fclose(f);
    releaseLines(&result);
    f=tmpfile();assert(f);
    for(int i=0;i<Rate*65;i++){short value=0;fwrite(&value,2,1,f);}
    rewind(f);
    assert(transcribe(f,Rate*65,Rate*65,1,r,&result,NULL)&&!result.count);
    fclose(f);
    SherpaOnnxDestroyOfflineRecognizer(r);
    puts("PASS WAV, truncated data, 65 seconds silence");
    return 0;
}
