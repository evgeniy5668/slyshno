#import "Bridge.h"
#include <sys/sysctl.h>

// Report fields come from constants, numeric counters and the OS version only.
// No device names, user paths, NSError text or recognizer output are exported.
static NSString *checkFolder(void){return join(root(),@"Проверки");}
static NSString *reportFile(NSString *dir){return join(dir,@"Слышно — проверка.txt");}
static NSString *checkHeader(void){
    char version[64]={0};
    size_t size=sizeof(version);
    if(sysctlbyname("kern.osproductversion",version,&size,NULL,0))strcpy(version,"?");
#if defined(__arm64__)
    NSString *arch=@"arm64";
#else
    NSString *arch=@"x86_64";
#endif
    return [NSString stringWithFormat:@"Слышно 2.3.0 · macOS %s · процесс %@\n",version,arch];
}

static BOOL containsText(NSString *path,const char *pattern){
    NSString *text=readText(path);
    return text.length && strstr(text.UTF8String,pattern)!=NULL;
}

static BOOL makeFixture(NSString *dir,NSString *dest,NSData *sample,BOOL partial){
    if(mkdir(dir.fileSystemRepresentation,0700) || !put(join(dir,@"folder"),dest) ||
       !put(join(dir,@"date"),@"example") ||
       !put(join(dir,@"ready"),[NSString stringWithFormat:@"%lu",sample.length/2]) ||
       ![sample writeToFile:trackPath(dir,0) options:0 error:NULL])return NO;
    if(partial)return put(join(dir,@"partial"),@"1");
    return [sample writeToFile:trackPath(dir,1) options:0 error:NULL];
}

static int exerciseSpeech(NSString *scratch,NSString *report,NSMutableString *log){
    NSData *sample=[NSData dataWithContentsOfFile:resource(@"example.pcm")];
    NSString *full=join(scratch,@"full"),*part=join(scratch,@"part");
    if(sample.length!=361280 || !makeFixture(full,scratch,sample,NO) ||
       !makeFixture(part,scratch,sample,YES))return 10;
    [log appendFormat:@"Две дорожки · запуск GigaAM v3\n"];
    if(!put(report,log))return 11;
    double start=currentTime();
    int code=recognize(full);
    [log appendFormat:@"Распознавание · код %d · %.2f с\n",code,currentTime()-start];
    if(code)return 20+code;
    NSString *first=readText(join(full,@"done"));
    if(![readText(join(full,@"channels")) isEqualToString:@"3"] ||
       !containsText(first,"лукоморья") || !containsText(first,"] Я") ||
       !containsText(first,"] Собеседники"))return 25;
    if(recognize(full)!=4)return 26;
    [log appendFormat:@"Обе дорожки, русский текст, защита от повтора · OK\nВосстановление · запуск\n"];
    if(!put(report,log))return 11;
    code=recognize(part);
    if(code)return 30+code;
    NSString *second=readText(join(part,@"done"));
    if(!second.length || [first isEqualToString:second] || !exists(first) ||
       !containsText(second,"пропуски") || !containsText(second,"лукоморья") ||
       ![sample isEqual:[NSData dataWithContentsOfFile:trackPath(part,0)]] ||
       exists(trackPath(part,1)))return 35;
    [log appendFormat:@"Восстановление, совпадение имён и сохранность исходника · OK\n"];
    return 0;
}

static int runDiagnostics(NSString *identifier){
    umask(0077);
    const char *token=identifier.UTF8String;
    if(!token || strlen(token)!=36 || strspn(token,"0123456789ABCDEFabcdef-")!=36)return 1;
    NSString *dir=join(checkFolder(),identifier);
    if(!privateDirectory(dir))return 1;
    NSString *report=reportFile(dir);
    NSMutableString *log=[NSMutableString string];
    [log appendFormat:@"%@Проверка локальной подписи\n",checkHeader()];
    if(!put(report,log))return 11;
    int signatureCode=verifyBundle([NSBundle mainBundle].bundlePath);
    [log appendFormat:@"Локальная подпись codesign · код %d\nCore Media · запуск\n",signatureCode];
    if(!put(report,log))return 11;
    int media=checkCoreMedia();
    [log appendFormat:@"Core Media · код %d\n",media];
    if(!put(report,log))return 11;
    NSString *scratch=join(NSTemporaryDirectory(),[NSUUID UUID].UUIDString);
    if(mkdir(scratch.fileSystemRepresentation,0700))return 10;
    int code=exerciseSpeech(scratch,report,log);
    if(![[NSFileManager defaultManager] removeItemAtPath:scratch error:NULL]){
        [log appendFormat:@"Не удалось убрать временный пример\n"];
        if(!code)code=12;
    }
    if(!code && media)code=5;
    if(!code && signatureCode)code=6;
    [log appendFormat:@"Автопроверка · %@ · код %d\n",code?@"ошибка":@"OK",code];
    return put(report,log)?code:11;
}
