// Keep the system and microphone timelines aligned across gaps and pauses.
// Capture callbacks must stay independent of model inference.
#import "Bridge.h"
#import "Audio.h"
#import "PCM.h"
#include <unistd.h>
#include <fcntl.h>
#include <sys/stat.h>
#include <sys/statvfs.h>

static NSString *trackPath(NSString *job,int ch){
    return [job stringByAppendingPathComponent:ch?@"mic.pcm":@"system.pcm"];
}
static double currentTime(void){return [NSProcessInfo processInfo].systemUptime;}

@interface Capture : NSObject<SCStreamDelegate,SCStreamOutput> {
    Input channels[2];
    int fallback[2],fallbackCode[2],received[2],dropped[2],lastCode[2],hz[2],layout[2],depth[2],signal[2];
    NSInteger systemCode;
    PCMStorage storage;
    dispatch_queue_t samples;
    double start,pausedTime,pauseStart,ptsOffset,lastAudio;
    BOOL ended,hasOffset;
    int64_t nextFlush;
    SCStream *stream;
}
@property(copy) NSString *job;
@property(copy) NSString *failure;
@property(copy) NSString *mic;
@property(copy) NSString *deviceID;
@property BOOL paused;
@property BOOL active;
@property BOOL gap;
@property(copy) NSString *warning;
-(void)begin:(void(^)(NSString *error))complete;
-(void)finish:(void(^)(int64_t n))complete;
-(double)elapsed;
-(void)flipPause;
-(void)readLevels:(float*)levels;
-(BOOL)missingStream;
-(NSString*)testSummary;
@end

@implementation Capture
-(NSString*)testSummary{
    @synchronized(self){
        NSMutableString *text=[NSMutableString string];
        [text appendFormat:@"Тест звука · %.1f с · %@ · код системы %ld\n",[self elapsed],
          self.failure?@"сбой":signal[0] && signal[1] && !self.gap?@"OK":@"проверьте сигнал",(long)systemCode];
        for(int i=0;i<2;i++){
            [text appendFormat:@"%@ · сигнал %@ · %d Гц · %d кан. · %d бит · блоки %d · пропуски %d · код %d · резерв %d (%d)\n",
                i?@"Микрофон":@"Mac",signal[i]?@"есть":@"нет",hz[i],layout[i],depth[i],received[i],dropped[i],lastCode[i],fallback[i],fallbackCode[i]];
        }
        return text;
    }
}
-(BOOL)missingStream{
    @synchronized(self){
        return _active && !_paused && [self elapsed]-lastAudio>=12;
    }
}
-(double)elapsed {
    @synchronized(self){return start?fmax(0,(_paused?pauseStart:currentTime())-start-pausedTime):0;}
}
-(void)flipPause {
    @synchronized(self){
        if(!_paused){
            pauseStart=currentTime();
            for(int i=0;i<2;i++){
                memset(channels[i].history,0,sizeof(channels[i].history));
                channels[i].phase=0;
                channels[i].peak=0;
                storage.missed[i]=0;
            }
            self.warning=nil;
        }
        else{
            lastAudio=pauseStart-start-pausedTime;
            pausedTime+=currentTime()-pauseStart;
        }
        _paused=!_paused;
    }
}
-(void)readLevels:(float*)levels{
    @synchronized(self){
        for(int i=0;i<2;i++){
            levels[i]=channels[i].peak;
            channels[i].peak=0;
        }
    }
}
-(void)begin:(void(^)(NSString *))complete {
    samples=dispatch_queue_create("ru.slyshno.audio",NULL);
    [AVCaptureDevice requestAccessForMediaType:AVMediaTypeAudio completionHandler:^(BOOL granted){
        if(!granted){self->systemCode=-1001;complete(@"Разрешите доступ к микрофону в настройках Mac.");return;}
        [SCShareableContent getShareableContentExcludingDesktopWindows:YES onScreenWindowsOnly:YES completionHandler:^(SCShareableContent *content,NSError *error){
            if(error || !content.displays.count){self->systemCode=error?error.code:-1002;complete(@"Проверьте разрешение на запись экрана и звука системы. Затем перезапустите «Слышно».");return;}
            AVCaptureDevice *mic=[AVCaptureDevice defaultDeviceWithMediaType:AVMediaTypeAudio];
            if(!mic){self->systemCode=-1003;complete(@"Не найден микрофон. Проверьте раздел «Звук» в настройках Mac.");return;}
            self.mic=mic.localizedName;
            self.deviceID=mic.uniqueID;
            SCContentFilter *filter=[[SCContentFilter alloc] initWithDisplay:content.displays.firstObject excludingWindows:[NSArray arrayWithObjects:NULL count:0]];
            SCStreamConfiguration *cfg=[SCStreamConfiguration new];
            cfg.capturesAudio=YES;
            cfg.captureMicrophone=YES;
            cfg.microphoneCaptureDeviceID=mic.uniqueID;
            cfg.excludesCurrentProcessAudio=YES;
            cfg.sampleRate=48000;cfg.channelCount=2;
            cfg.width=16;cfg.height=16;cfg.minimumFrameInterval=CMTimeMake(1,1);cfg.showsCursor=NO;
            self->stream=[[SCStream alloc] initWithFilter:filter configuration:cfg delegate:self];
            NSError *err=nil;
            if(![self->stream addStreamOutput:self type:SCStreamOutputTypeAudio sampleHandlerQueue:self->samples error:&err] ||
               ![self->stream addStreamOutput:self type:SCStreamOutputTypeMicrophone sampleHandlerQueue:self->samples error:&err]){
                self->systemCode=err.code;
                complete(err.localizedDescription ?: @"Не удалось открыть оба канала.");return;
            }
            if(self.job){
                struct statvfs space;
                if(statvfs(self.job.fileSystemRepresentation,&space) || space.f_bavail*space.f_frsize<67108864ULL){
                    complete(@"Нужно освободить место на диске.");return;
                }
                for(int i=0;i<2;i++){
                    int fd=open(trackPath(self.job,i).fileSystemRepresentation,O_CREAT|O_EXCL|O_WRONLY,0600);
                    if(fd<0 || !(self->channels[i].file=fdopen(fd,"wb"))){
                        if(fd>=0)close(fd);
                        complete(@"Не удалось создать временную запись.");return;
                    }
                }
            }
            [self->stream startCaptureWithCompletionHandler:^(NSError *err){
                @synchronized(self){
                    if(err)self->systemCode=err.code;
                    if(!err){self->start=currentTime();self->_active=YES;}
                }
                complete(err.localizedDescription);
            }];
        }];
    }];
}
-(void)stream:(SCStream*)sender didStopWithError:(NSError*)error{
    @synchronized(self){systemCode=error.code;}
    self.failure=error.localizedDescription ?: @"Поток остановлен системой.";
}
-(void)stream:(SCStream*)sender didOutputSampleBuffer:(CMSampleBufferRef)buffer ofType:(SCStreamOutputType)type {
    if(type!=SCStreamOutputTypeAudio && type!=SCStreamOutputTypeMicrophone)return;
    @synchronized(self){
        if(ended || !_active || _paused || self.failure)return;
        long count=CMSampleBufferGetNumSamples(buffer);
        if(count<=0)return;
        CMFormatDescriptionRef description=CMSampleBufferGetFormatDescription(buffer);
        const AudioStreamBasicDescription *fmt=description?CMAudioFormatDescriptionGetStreamBasicDescription(description):NULL;
        if(!fmt || fmt->mFormatID!=0x6c70636d || count>384000 || !isfinite(fmt->mSampleRate) || fmt->mSampleRate<8000 || fmt->mSampleRate>384000){
            self.failure=@"Не поддерживается формат звука.";return;
        }
        unsigned flags=fmt->mFormatFlags, bits=fmt->mBitsPerChannel;
        int fp=(flags&1)!=0;
        if((flags&2) || (fp && bits!=32) || (!fp && (!(flags&4) || (bits!=16 && bits!=32)))){
            self.failure=@"Не удалось прочитать формат микрофона.";return;
        }
        int channel=type==SCStreamOutputTypeMicrophone?1:0;
        int rate=(int)fmt->mSampleRate;
        unsigned nc=fmt->mChannelsPerFrame;
        int planar=(flags&32)!=0;
        int32_t code=copyPCM(&storage,buffer,(int)count,nc,bits/8,fmt->mBytesPerFrame,planar);
        if(!_job){
            hz[channel]=rate;layout[channel]=(int)nc;depth[channel]=(int)bits;
            if(storage.fallbackCode && !code){fallback[channel]++;fallbackCode[channel]=storage.fallbackCode;}
            if(code){dropped[channel]++;lastCode[channel]=code;}else received[channel]++;
        }
        if(code)self.gap=YES;
        if(gapTooLong(&storage,channel,(int)count,rate,code)){
            self.failure=[NSString stringWithFormat:@"%@ · ошибка чтения %d. Запись остановлена.",channel?@"Микрофон":@"Звук Mac",code];
            return;
        }
        if(code){
            self.warning=[NSString stringWithFormat:@"%@ · пропуск звука (%d)",channel?@"Микрофон":@"Звук Mac",code];
            return;
        }
        if(!storage.missed[0] && !storage.missed[1] && self.warning)self.warning=nil;
        double now=[self elapsed],pts=CMTimeGetSeconds(CMSampleBufferGetPresentationTimeStamp(buffer));
        lastAudio=now;
        double estimate=now-(double)count/rate;
        if(!hasOffset && isfinite(pts)){ptsOffset=pts-estimate-pausedTime;hasOffset=YES;}
        double position=pts-ptsOffset-pausedTime;
        if(!isfinite(position) || fabs(position-estimate)>.75)position=estimate;
        int64_t at=llround(position*16000);
        BOOL ok=YES;
        for(int k=0;k<count && ok;k+=2048){
            float mono[2048];
            int n=(int)(count-k>2048?2048:count-k);
            downmix(storage.bytes,(int)count,(int)nc,planar,fp,bits,k,n,mono);
            ok=audioBlock(&channels[channel],mono,n,rate,at+(int64_t)k*16000/rate);
        }

        if(!_job && channels[channel].peak>.001f)signal[channel]=1;
        if(_job && now*16000>nextFlush){
            nextFlush=(int64_t)((now+3)*16000);
            struct statvfs space;
            if(!statvfs(_job.fileSystemRepresentation,&space) && space.f_bavail*space.f_frsize<16777216ULL){
                self.failure=@"На диске осталось мало места. Освободите место и выберите «Восстановить».";
                return;
            }
            for(int i=0;i<2;i++){
                if(!pad(&channels[i],(int64_t)((now-1)*16000)) || fflush(channels[i].file))ok=NO;
            }
        }
        if(!ok)self.failure=@"Не удалось сохранить звук. Проверьте место на диске.";
    }
}
-(void)finish:(void(^)(int64_t))complete {
    void (^closeFiles)(NSError*)=^(NSError *err){
        dispatch_async(self->samples,^{
            @synchronized(self){
                if(self->ended)return;
                self->ended=YES;
                self->_active=NO;
                if(err && !self.failure)self.failure=err.localizedDescription;
                int64_t n=llround([self elapsed]*16000);
                for(int i=0;i<2;i++)if(self->channels[i].cursor>n)n=self->channels[i].cursor;
                for(int i=0;i<2;i++){
                    Input *c=&self->channels[i];
                    if(!c->file)continue;
                    if(!pad(c,n) || fflush(c->file) || fsync(fileno(c->file)))self.failure=@"На диске не хватило места.";
                    if(fclose(c->file))self.failure=@"Не удалось завершить запись.";
                    c->file=NULL;
                }
                free(self->storage.bytes);self->storage.bytes=NULL;
                self->stream=nil;
                dispatch_async(dispatch_get_main_queue(),^{complete(n);});
            }
        });
    };
    if(stream && self.active)[stream stopCaptureWithCompletionHandler:closeFiles];
    else closeFiles(nil);
}
@end
