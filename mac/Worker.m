// Recognition runs in a separate process. The done marker refers to a
// published Markdown file whose bytes were read back and checked.
#import "Bridge.h"
#import "Speech.h"
#import "AudioProbe.m"
#include <sys/stat.h>
#include <unistd.h>
#include <fcntl.h>
#include <errno.h>

static BOOL privateDirectory(NSString *path){
    struct stat st;
    return path.length && !lstat(path.fileSystemRepresentation,&st) && S_ISDIR(st.st_mode) && st.st_uid==getuid();
}
static int64_t trackSize(NSString *path){
    struct stat st;
    if(lstat(path.fileSystemRepresentation,&st))return errno==ENOENT?0:-1;
    return S_ISREG(st.st_mode) && st.st_uid==getuid() && st.st_nlink==1?st.st_size:-1;
}
static NSString *join(NSString *a,NSString *b){return [a stringByAppendingPathComponent:b];}
static NSString *readText(NSString *path){return [NSString stringWithContentsOfFile:path encoding:NSUTF8StringEncoding error:NULL];}
static BOOL put(NSString *path,NSString *text){return [text writeToFile:path atomically:YES encoding:NSUTF8StringEncoding error:NULL];}
static BOOL mkdirs(NSString *s){return [[NSFileManager defaultManager] createDirectoryAtPath:s withIntermediateDirectories:YES attributes:nil error:NULL];}
static NSString *stamp(int64_t length){
    long t=length/16000;
    return [NSString stringWithFormat:@"%02ld:%02ld:%02ld",t/3600,t/60%60,t%60];
}
static BOOL matches(NSString *name,const char *digest){
    NSData *d=[NSData dataWithContentsOfFile:name];
    if(!d || d.length>UINT32_MAX)return NO;
    unsigned char hash[32];
    CC_SHA256(d.bytes,(uint32_t)d.length,hash);
    char text[65];
    for(int i=0;i<32;i++)snprintf(text+i*2,3,"%02x",hash[i]);
    return !strcmp(text,digest);
}
static NSString *progressPath;
static void progress(int v){
    // Repeated percentages are still evidence of completed blocks on long recordings.
    static int sequence,previous=-1;
    static double nextUpdate;
    double now=[NSProcessInfo processInfo].systemUptime;
    if(v==previous && now<nextUpdate)return;
    nextUpdate=now+1;previous=v;
    put(progressPath,[NSString stringWithFormat:@"%d:%d",v,++sequence]);
}

static BOOL publish(NSString *job,NSString *text){
    NSString *folder=readText(join(job,@"folder"));
    if(!folder.length || folder.fileSystemRepresentation[0]!='/' || !mkdirs(folder))return NO;
    NSString *temporary=join(folder,[[NSUUID UUID].UUIDString stringByAppendingString:@".tmp"]);
    NSData *bytes=[text dataUsingEncoding:NSUTF8StringEncoding];
    int fd=open(temporary.fileSystemRepresentation,O_WRONLY|O_CREAT|O_EXCL,0600);
    if(fd<0)return NO;
    size_t written=0;
    while(written<bytes.length){
        ssize_t step=write(fd,(const char*)bytes.bytes+written,bytes.length-written);
        if(step<0 && errno==EINTR)continue;
        if(step<=0)break;
        written+=(size_t)step;
    }
    BOOL ok=written==bytes.length && fsync(fd)==0;
    if(close(fd))ok=NO;
    if(ok && [bytes isEqual:[NSData dataWithContentsOfFile:temporary]]){
        NSString *base=readText(join(job,@"date"));
        if(!base.length || base.length>64 || strchr(base.UTF8String,'/'))base=[NSUUID UUID].UUIDString;
        for(int i=0;i<1000;i++){
            NSString *leaf=[NSString stringWithFormat:@"%@ · Встреча%@.md",base,i?[NSString stringWithFormat:@" (%d)",i]:@""];
            NSString *target=join(folder,leaf);
            if(renamex_np(temporary.fileSystemRepresentation,target.fileSystemRepresentation,RENAME_EXCL)==0){
                return [bytes isEqual:[NSData dataWithContentsOfFile:target]] && put(join(job,@"done"),target);
            }
            if(errno!=EEXIST)break;
        }
    }
    unlink(temporary.fileSystemRepresentation);
    return NO;
}

int recognize(NSString *job){
    umask(0077);
    if(!privateDirectory(job) || readText(join(job,@"done")))return 4;
    NSData *ready=[NSData dataWithContentsOfFile:join(job,@"ready")];
    int64_t n=frameCount(ready.bytes,ready.length);
    if(!n)return 4;
    BOOL partial=readText(join(job,@"partial"))!=nil;
    int64_t sizes[2]={trackSize(join(job,@"system.pcm")),trackSize(join(job,@"mic.pcm"))};
    if(recoveryLength(sizes[0],sizes[1])!=n || (!partial && (sizes[0]!=n*2 || sizes[1]!=n*2)))return 4;
    NSString *resources=[NSBundle mainBundle].resourcePath;
    // The parent also selects Resources as the working directory.
    if(resources && chdir(resources.fileSystemRepresentation))return 4;
    @autoreleasepool {
        if(!matches(@"model.int8.onnx","d5fea8df94263c285e54b21e5774b707c707192d3bdbeffd7b1eb07fb6743b35") ||
           !matches(@"tokens.txt","142de7570b3de5b3035ce111a89c228e80e6085273731d944093ddf24fa539cd"))return 4;
    }
    if(readText(join(job,@"example"))){
        int code=checkCoreMedia();
        if(code){
            put(join(job,@"diagnostic"),[NSString stringWithFormat:@"%d",code]);
            return 5;
        }
    }
    progressPath=join(job,@"progress");
    const SherpaOnnxOfflineRecognizer *model=modelOpen();
    if(!model)return 4;
    Lines list={0};
    int status=0;
    for(int ch=0;ch<2;ch++){
        progress(speechProgress(ch,0,n));
        NSString *path=join(job,ch?@"mic.pcm":@"system.pcm");
        if(!sizes[ch])continue;
        int fd=open(path.fileSystemRepresentation,O_RDONLY|O_NOFOLLOW|O_NONBLOCK);
        FILE *f=fd<0?NULL:fdopen(fd,"rb");
        if(!f && fd>=0)close(fd);
        struct stat st;
        if(!f || fstat(fd,&st) || !S_ISREG(st.st_mode) || st.st_size!=sizes[ch] ||
           !transcribe(f,n,sizes[ch]/2,ch,model,&list,progress))status=4;
        if(f)fclose(f);
        if(status)break;
    }
    SherpaOnnxDestroyOfflineRecognizer(model);
    if(!status && !list.count)status=2;
    if(!status){
        progress(99);
        qsort(list.items,list.count,sizeof(Line),compareLine);
        NSMutableString *md=[NSMutableString string];
        [md appendFormat:@"# Встреча · %@\n\nДлительность записи · %@\n",readText(join(job,@"date")),stamp(n)];
        if(partial)[md appendFormat:@"\n> В записи возможны пропуски звука. Проверьте текст.\n"];
        int channels=0;
        for(int i=0;i<list.count;i++){
            Line line=list.items[i];
            NSString *s=[NSString stringWithUTF8String:line.words];
            if(!s || line.at<0 || line.at>=n){status=4;break;}
            channels|=1<<line.channel;
            [md appendFormat:@"\n[%@] %@\n%@\n",stamp(line.at),line.channel?@"Я":@"Собеседники",s];
        }
        if(!status && (!put(join(job,@"channels"),[NSString stringWithFormat:@"%d",channels]) || !publish(job,md)))status=3;
    }
    releaseLines(&list);
    return status;
}
