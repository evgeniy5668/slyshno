#import "Release.h"

static int runUtility(NSString *path,NSArray *arguments){
    NSTask *task=[NSTask new];
    task.executableURL=[NSURL fileURLWithPath:path];
    task.arguments=arguments;
    if(![task launchAndReturnError:NULL])return -1;
    [task waitUntilExit];
    return task.terminationStatus;
}
static int verifyBundle(NSString *path){
    return runUtility(@"/usr/bin/codesign",@[@"--verify",@"--deep",@"--strict",path]);
}
static NSString *releaseOf(NSBundle *bundle){
    if(![bundle.bundleIdentifier isEqualToString:@"ru.slyshno.Prism"])return nil;
    id v=[bundle objectForInfoDictionaryKey:@"CFBundleShortVersionString"];
    return [v isKindOfClass:[NSString class]] && releaseNumber([v UTF8String])>=0?v:nil;
}
static BOOL anotherCopy(void){
    return [NSRunningApplication runningApplicationsWithBundleIdentifier:@"ru.slyshno.Prism"].count>1;
}
static BOOL sameDirectory(NSString *path,struct stat original){
    struct stat s;
    return lstat(path.fileSystemRepresentation,&s)==0 && S_ISDIR(s.st_mode)
        && s.st_dev==original.st_dev && s.st_ino==original.st_ino;
}
static void replaceBundle(NSString *target,struct stat old,NSString *version){
    NSFileManager *fm=[NSFileManager defaultManager];
    NSString *parent=[target stringByDeletingLastPathComponent];
    NSString *stage=join(parent,[NSString stringWithFormat:@".Slyshno-%@",[NSUUID UUID].UUIDString]);
    NSString *copy=join(stage,@"Слышно.app");
    NSError *error=nil;
    if(mkdir(stage.fileSystemRepresentation,0700)!=0){
        note(@"Нет доступа к папке приложения",parent);return;
    }
    if(![fm copyItemAtPath:[NSBundle mainBundle].bundlePath toPath:copy error:&error]
       || ![releaseOf([NSBundle bundleWithPath:copy]) isEqualToString:version]
       || verifyBundle(copy)!=0 || anotherCopy() || !sameDirectory(target,old)
       || renamex_np(copy.fileSystemRepresentation,target.fileSystemRepresentation,RENAME_SWAP)!=0){
        [fm removeItemAtPath:stage error:NULL];
        note(@"Обновление не установлено",error.localizedDescription ?: @"Проверьте архив, доступ к папке и закройте другие копии «Слышно».");return;
    }
    if(runUtility(@"/usr/bin/open",@[@"-n",target])!=0){
        if(sameDirectory(copy,old) && renamex_np(copy.fileSystemRepresentation,target.fileSystemRepresentation,RENAME_SWAP)==0){
            [fm removeItemAtPath:stage error:NULL];
            note(@"Не удалось открыть приложение",@"Прежняя версия восстановлена.");
        }else note(@"Прежняя копия осталась здесь",copy);
        return;
    }
    if(![fm trashItemAtURL:[NSURL fileURLWithPath:stage] resultingItemURL:NULL error:NULL])
        note(@"Прежняя копия осталась здесь",copy);
}
// Only the explicitly opened new bundle can initiate replacement.
static BOOL offerUpgrade(void){
    NSBundle *source=[NSBundle mainBundle];
    NSString *version=releaseOf(source);
    struct stat current,old;
    if(!version || stat(source.bundlePath.fileSystemRepresentation,&current)!=0)return NO;
    NSString *paths[]={join(NSHomeDirectory(),@"Applications/Слышно.app"),@"/Applications/Слышно.app"};
    NSString *target=nil;
    for(int i=0;i<2;i++){
        struct stat info;
        if(lstat(paths[i].fileSystemRepresentation,&info)!=0)continue;
        if(sameDirectory(paths[i],current))return NO;
        if(!S_ISDIR(info.st_mode) || target){
            note(@"Нельзя однозначно выбрать приложение",@"Проверьте обе папки «Программы» и откройте нужную копию.");return YES;
        }
        target=paths[i];old=info;
    }
    if(!target)return NO;
    NSString *previous=releaseOf([NSBundle bundleWithPath:target]);
    if(!previous || releaseNumber(previous.UTF8String)>releaseNumber(version.UTF8String)){
        note(@"Замена отменена",@"В «Программах» уже есть более новая версия или неизвестное приложение.");return YES;
    }
    if(anotherCopy()){
        note(@"«Слышно» уже работает",@"Завершите запись и обработку, нажмите «Выход» в старой версии и снова откройте новую.");return YES;
    }
    if(releaseNumber(previous.UTF8String)==releaseNumber(version.UTF8String))return NO;
    [NSApp activateIgnoringOtherApps:YES];
    NSAlert *a=[NSAlert new];
    a.messageText=[NSString stringWithFormat:@"Обновить «Слышно» с %@ до %@?",previous,version];
    a.informativeText=[NSString stringWithFormat:@"%@\n\nВстречи и настройки сохранятся. Прежняя копия попадёт в Корзину.",target];
    [a addButtonWithTitle:@"Обновить и открыть"];[a addButtonWithTitle:@"Отмена"];
    if([a runModal]==1000)replaceBundle(target,old,version);
    return YES;
}
