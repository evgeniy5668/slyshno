#import "Bridge.h"
#import "PanelKeys.h"
#import "Capture.m"
#import "Worker.m"

static NSString *resource(NSString *file){return join([NSBundle mainBundle].resourcePath,file);}
static BOOL exists(NSString *s){return [[NSFileManager defaultManager] fileExistsAtPath:s];}
static NSColor *rgb(int code,double alpha){
    return [NSColor colorWithSRGBRed:((code>>16)&255)/255. green:((code>>8)&255)/255. blue:(code&255)/255. alpha:alpha];
}
static void onUI(void(^f)(void)){dispatch_async(dispatch_get_main_queue(),f);}
static NSString *dateString(void){
    NSDateFormatter *fmt=[NSDateFormatter new];fmt.dateFormat=@"yyyy-MM-dd_HH-mm-ss";
    return [fmt stringFromDate:[NSDate date]];
}
static NSString *root(void){return join(NSHomeDirectory(),@"Library/Application Support/Слышно");}
static NSString *queueRoot(void){return join(root(),@"Queue");}
static void cleanupJob(NSString *dir){
    NSString *files[]={@"folder",@"date",@"ready",@"example",@"diagnostic",@"progress",@"channels",@"done",@"mic.pcm",@"system.pcm"};
    for(size_t i=0;i<sizeof(files)/sizeof(*files);i++)unlink(join(dir,files[i]).fileSystemRepresentation);
    rmdir(dir.fileSystemRepresentation);
}
static NSString *folder(void){
    NSString *s=[[NSUserDefaults standardUserDefaults] stringForKey:@"folder"];
    return s.length?s:join(root(),@"Встречи");
}
static void openFile(NSString *s){
    if(s.length)[[NSWorkspace sharedWorkspace] openURL:[NSURL fileURLWithPath:s]];
}
static void note(NSString *title,NSString *details){
    [NSApp activateIgnoringOtherApps:YES];
    NSAlert *a=[NSAlert new];a.messageText=title;a.informativeText=details ?: @"";
    [a addButtonWithTitle:@"Понятно"];[a runModal];
}
#import "Upgrade.m"
#import "Diagnostics.m"
@interface PrismWindow:NSWindow
@property(copy)void (^keyHandler)(NSEvent*);
@end
@implementation PrismWindow
-(BOOL)canBecomeKeyWindow{return YES;}
-(void)sendEvent:(NSEvent*)event{
    if(event.type==NSEventTypeKeyDown && self.keyHandler){self.keyHandler(event);return;}
    [super sendEvent:event];
}
-(BOOL)performKeyEquivalent:(NSEvent*)event{
    if(event.type==NSEventTypeKeyDown && self.keyHandler){self.keyHandler(event);return YES;}
    return [super performKeyEquivalent:event];
}
@end

@interface App:NSObject<NSApplicationDelegate>{
    NSStatusItem *item;
    EventHotKeyRef panelKey;
    EventHandlerRef handler;
    unsigned generation,keyCode,modifiers;
    BOOL keyProblem;
    NSButton *keyButton;
    NSTextField *keyHint;
    PrismWindow *window;
    NSView *body;
    NSTextField *status,*timeLabel,*alert,*device,*result;
    NSButton *pauseButton,*recordButton,*openButton;
    NSView *meter[2],*dot;
    NSTimer *timer;
    Capture *capture;
    BOOL connecting,stopping,testing;
    NSString *job,*last,*taskJob,*summary;
    NSTask *task,*diagnostic;
    NSString *checkDir,*autoLog,*checkStatus;
    NSTimer *checkTimeout;
    double checkStarted,ignoreShortcutUntil;
    BOOL checkingDevices;
    NSMutableArray *jobs,*failed;
    double levels[2],heard[2],nextDeviceCheck;
    int page,percent;
    double lastUpdate,nextPoll,hideAt;
    NSString *lastEvent;
    NSView *fill;
    NSTextField *stageLabel,*percentLabel,*detailLabel;
    BOOL showStrip,failedTask,partialResult;
}
-(void)panelPressed:(unsigned)identifier;
@end

enum {PanelSignature=0x536c7968};
static OSStatus panelReleased(EventHandlerCallRef next,EventRef event,void *context){
    EventHotKeyID token={0};
    if(GetEventParameter(event,kEventParamDirectObject,typeEventHotKeyID,NULL,sizeof(token),NULL,&token)
       || token.signature!=PanelSignature)return eventNotHandledErr;
    [(__bridge App*)context panelPressed:token.id];return 0;
}

@implementation App
#include "PanelShortcut.inc"
-(void)applicationDidFinishLaunching:(NSNotification*)notification{
    umask(0077);
    if(offerUpgrade()){[NSApp terminate:nil];return;}
    mkdirs(queueRoot());
    jobs=[NSMutableArray array];failed=[NSMutableArray array];
    NSArray *names=[[[NSFileManager defaultManager] contentsOfDirectoryAtPath:queueRoot() error:NULL] sortedArrayUsingSelector:@selector(compare:)];
    for(NSUInteger i=0;i<names.count;i++){
        NSString *dir=join(queueRoot(),[names objectAtIndexedSubscript:i]);
        if(!privateDirectory(dir) || exists(join(dir,@"done")))continue;
        if(exists(join(dir,@"folder")) && (exists(trackPath(dir,0)) || exists(trackPath(dir,1))))[failed addObject:dir];
    }
    item=[[NSStatusBar systemStatusBar] statusItemWithLength:-1];
    item.button.target=self;item.button.action=@selector(toggle:);
    item.button.toolTip=@"Слышно";
    [self updateIcon];
    window=[[PrismWindow alloc] initWithContentRect:NSMakeRect(0,0,368,384) styleMask:NSWindowStyleMaskBorderless backing:NSBackingStoreBuffered defer:NO];
    window.releasedWhenClosed=NO;window.opaque=NO;window.backgroundColor=[NSColor clearColor];
    window.hasShadow=YES;window.movableByWindowBackground=YES;window.level=NSFloatingWindowLevel;
    window.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary;
    [self setupShortcut];
    [self home:nil];
    [NSApp setServicesProvider:self];
}
// Services can launch the app even when there is no menu-bar process.
-(void)openSlyshno:(NSPasteboard*)board userData:(NSString*)data error:(NSString**)error{
    if(page==3 && !task && !window.isVisible)[self home:nil];else [self reveal];
}
-(void)updateIcon{
    NSString *symbol=capture?(capture.paused?@"pause.circle.fill":@"record.circle"):(task?@"waveform.badge.clock":@"waveform");
    NSImage *img=[NSImage imageWithSystemSymbolName:symbol accessibilityDescription:@"Слышно"];
    if(!img)img=[NSImage imageWithSystemSymbolName:@"waveform" accessibilityDescription:@"Слышно"];
    item.button.image=img;item.button.imagePosition=2;
    item.button.contentTintColor=(capture && !testing)?rgb(0xff3655,1):nil;
    item.button.title=(capture && !testing)?(capture.paused?@"  Пауза":@"  REC"):task?[NSString stringWithFormat:@"  %d%%",percent]:@"";
}
-(BOOL)applicationShouldHandleReopen:(NSApplication*)app hasVisibleWindows:(BOOL)visible{
    if(page==3 && !task && !window.isVisible)[self home:nil];else [self reveal];
    return YES;
}
-(void)reveal{
    [NSApp activateIgnoringOtherApps:YES];[window makeKeyAndOrderFront:nil];
}
-(void)toggle:(id)sender{
    if(page==3 && !window.isVisible && !task){[self home:nil];return;}
    if(window.isVisible){
        if(window.keyHandler)[self stopEditingKey];
        [window orderOut:nil];
        if(capture && !testing)[NSApp deactivate];
    }
    else [self reveal];
}
-(void)applicationDidResignActive:(NSNotification*)notification{
    if(window.keyHandler)[self stopEditingKey];
    if(page==2 && capture && !testing && !stopping)[window orderOut:nil];
}
-(void)layout:(int)number width:(double)width height:(double)height{
    window.keyHandler=nil;keyButton=nil;keyHint=nil;
    page=number;
    fill=nil;stageLabel=nil;percentLabel=nil;detailLabel=nil;hideAt=0;
    status=nil;timeLabel=nil;alert=nil;device=nil;result=nil;pauseButton=nil;recordButton=nil;openButton=nil;
    meter[0]=meter[1]=dot=nil;
    NSWindow *anchor=item.button.window;
    NSScreen *screen=anchor.screen ?: [NSScreen mainScreen];
    NSRect area=screen.visibleFrame;
    double x=area.origin.x+area.size.width-width-15;
    double y=area.origin.y+area.size.height-height-12;
    if(anchor && anchor.frame.size.width>0){
        double center=anchor.frame.origin.x+anchor.frame.size.width/2;
        x=fmax(area.origin.x+10,fmin(x,center-width/2));
    }
    y=fmax(area.origin.y+8,y);
    [window setFrame:NSMakeRect(x,y,width,height) display:NO];
    NSRect frame=NSMakeRect(0,0,width,height);
    body=[[NSView alloc] initWithFrame:frame];
    double radius=number>=2?25:32;
    body.wantsLayer=YES;body.layer.cornerRadius=radius;body.layer.masksToBounds=YES;
    Class glassClass=NSClassFromString(@"NSGlassEffectView");
    if(glassClass){
        NSGlassEffectView *glass=[[glassClass alloc] initWithFrame:frame];
        glass.cornerRadius=radius;
        glass.wantsLayer=YES;glass.layer.cornerRadius=radius;glass.layer.masksToBounds=YES;
        glass.contentView=body;window.contentView=glass;
    }else{
        NSVisualEffectView *frost=[[NSVisualEffectView alloc] initWithFrame:frame];
        frost.blendingMode=NSVisualEffectBlendingModeBehindWindow;
        frost.material=NSVisualEffectMaterialHUDWindow;frost.state=NSVisualEffectStateActive;
        frost.maskImage=[NSImage imageWithSize:frame.size flipped:NO drawingHandler:^BOOL(NSRect rect){
            [[NSColor whiteColor] setFill];
            [[NSBezierPath bezierPathWithRoundedRect:rect xRadius:radius yRadius:radius] fill];
            return YES;
        }];
        frost.wantsLayer=YES;frost.layer.cornerRadius=radius;frost.layer.masksToBounds=YES;
        [frost addSubview:body];window.contentView=frost;
    }
    [window invalidateShadow];
    onUI(^{[self->window invalidateShadow];});
}
-(NSTextField*)label:(NSString*)s frame:(NSRect)f size:(double)size weight:(double)weight{
    NSTextField *l=[NSTextField wrappingLabelWithString:s];l.frame=f;l.textColor=[NSColor labelColor];
    l.font=[NSFont systemFontOfSize:size weight:weight];[body addSubview:l];return l;
}
-(NSButton*)button:(NSString*)s frame:(NSRect)f action:(SEL)a tone:(int)t{
    NSButton *b=[NSButton buttonWithTitle:s target:self action:a];b.frame=f;
    b.bordered=NO;b.font=[NSFont systemFontOfSize:t==1?16:13 weight:.25];
    b.wantsLayer=YES;b.layer.cornerRadius=f.size.height/2;
    b.layer.backgroundColor=rgb(t==1?0x292847:t==2?0xe62b52:0x8483bb,t?1:.16).CGColor;
    b.contentTintColor=t?[NSColor whiteColor]:[NSColor labelColor];
    if(t)b.attributedTitle=[[NSAttributedString alloc] initWithString:s attributes:@{NSForegroundColorAttributeName:[NSColor whiteColor],NSFontAttributeName:b.font}];
    [body addSubview:b];return b;
}
-(NSView*)block:(NSRect)frame color:(NSColor*)color{
    NSView *v=[[NSView alloc] initWithFrame:frame];v.wantsLayer=YES;v.layer.cornerRadius=frame.size.height/2;
    v.layer.backgroundColor=color.CGColor;[body addSubview:v];return v;
}
-(void)image:(NSString*)file frame:(NSRect)frame{
    NSImageView *v=[[NSImageView alloc] initWithFrame:frame];
    v.image=[[NSImage alloc] initWithContentsOfFile:resource(file)];v.imageScaling=NSImageScaleProportionallyUpOrDown;[body addSubview:v];
}
-(void)home:(id)sender{
    if(capture || connecting || stopping)return;
    [self layout:0 width:370 height:402];
    [self image:@"Logo.png" frame:NSMakeRect(22,345,36,36)];
    [self label:@"Слышно" frame:NSMakeRect(67,344,150,35) size:25 weight:.37];
    [self button:@"Настройки" frame:NSMakeRect(218,347,90,32) action:@selector(settings:) tone:0];
    [self button:@"×" frame:NSMakeRect(316,347,32,32) action:@selector(toggle:) tone:0];
    [self image:@"Glass.png" frame:NSMakeRect(0,227,370,119)];
    status=[self label:@"" frame:NSMakeRect(12,204,346,26) size:13 weight:.14];status.alignment=NSTextAlignmentCenter;
    recordButton=[self button:@"Начать запись" frame:NSMakeRect(20,146,330,51) action:@selector(record:) tone:1];
    [self block:NSMakeRect(49,165,13,13) color:rgb(0xff465f,1)];
    [self button:@"Тест звука" frame:NSMakeRect(20,96,159,39) action:@selector(test:) tone:0];
    [self button:@"Мои встречи" frame:NSMakeRect(190,96,160,39) action:@selector(files:) tone:0];
    [self button:@"Проверка" frame:NSMakeRect(20,50,91,34) action:@selector(diagnose:) tone:0];
    openButton=[self button:@"Открыть текст" frame:NSMakeRect(118,50,139,34) action:@selector(last:) tone:0];
    [self button:@"Выход" frame:NSMakeRect(264,50,86,34) action:@selector(quit:) tone:0];
    result=[self label:@"Звук и текст остаются на Mac" frame:NSMakeRect(17,12,336,29) size:11.5 weight:0];
    result.alignment=NSTextAlignmentCenter;result.textColor=[NSColor secondaryLabelColor];
    [self refresh];[self reveal];
}
-(void)refresh{
    if(page==3){[self drawProgress];return;}
    if(page!=0)return;
    if(connecting){status.stringValue=@"Ожидаем разрешения macOS…";return;}
    if(task){
        status.stringValue=[NSString stringWithFormat:@"%@  ·  %d %%", [self phase], percent];
    }else status.stringValue=failed.count?@"Осталась незавершённая запись":@"Всё готово к записи";
    openButton.title=failed.count?@"Восстановить":@"Открыть текст";
    openButton.enabled=failed.count || last.length;
    result.stringValue=summary ?: @"Распознавание на Mac  ·  GigaAM v3";
    recordButton.enabled=!connecting;
}
-(void)settings:(id)sender{
    if(connecting || capture)return;
    [self layout:1 width:390 height:515];
    [self label:@"Настройки · 2.3" frame:NSMakeRect(24,457,240,37) size:24 weight:.36];
    [self button:@"Готово" frame:NSMakeRect(281,462,85,33) action:@selector(home:) tone:0];
    [self label:@"Вызов панели" frame:NSMakeRect(24,414,140,26) size:15 weight:.3];
    keyButton=[self button:@"" frame:NSMakeRect(157,410,151,35) action:@selector(editKey:) tone:0];
    [self button:@"Выкл." frame:NSMakeRect(314,410,55,35) action:@selector(disableKey:) tone:0];
    keyHint=[self label:@"" frame:NSMakeRect(24,361,342,43) size:12 weight:0];
    [self stopEditingKey];
    [self label:@"Звук встречи" frame:NSMakeRect(24,331,335,23) size:15 weight:.3];
    [self label:@"Звук Mac и микрофон выбираются автоматически. При смене микрофона запись остановится." frame:NSMakeRect(24,282,341,47) size:13 weight:0];
    [self label:@"Папка с расшифровками" frame:NSMakeRect(24,250,340,24) size:15 weight:.3];
    NSTextField *path=[self label:folder() frame:NSMakeRect(24,207,341,43) size:12 weight:0];path.toolTip=folder();
    [self button:@"Выбрать папку" frame:NSMakeRect(22,164,166,35) action:@selector(pick:) tone:0];
    [self button:@"Инструкция" frame:NSMakeRect(198,164,166,35) action:@selector(guide:) tone:0];
    NSButton *login=[NSButton checkboxWithTitle:@"Открывать при входе в macOS" target:self action:@selector(login:)];
    login.frame=NSMakeRect(24,118,346,32);login.state=[SMAppService mainAppService].status==1;
    [body addSubview:login];
    [self button:@"Запуск после выхода" frame:NSMakeRect(22,76,346,35) action:@selector(serviceHelp:) tone:0];
    [self label:@"Микрофон пишется даже при выключенном звуке в звонке. Предупредите участников." frame:NSMakeRect(24,14,344,50) size:12 weight:0];
    [self reveal];
}
-(void)login:(NSButton*)b{
    SMAppService *service=[SMAppService mainAppService];
    NSError *err=nil;
    BOOL ok=b.state==1?[service registerAndReturnError:&err]:[service unregisterAndReturnError:&err];
    b.state=service.status==1;
    if(!ok || service.status==2)note(@"Автозапуск",err.localizedDescription ?: @"Подтвердите запуск в настройках macOS.");
}
-(void)pick:(id)sender{
    NSOpenPanel *p=[NSOpenPanel openPanel];p.canChooseDirectories=YES;p.canChooseFiles=NO;p.canCreateDirectories=YES;
    if([p runModal]==NSModalResponseOK && p.URL.path.length){
        [[NSUserDefaults standardUserDefaults] setObject:p.URL.path forKey:@"folder"];[self settings:nil];
    }
}
-(void)guide:(id)sender{openFile(resource(@"Start.html"));}
-(void)files:(id)sender{if(mkdirs(folder()))openFile(folder());else note(@"Папка недоступна",@"Выберите другую папку в настройках.");}
-(void)quit:(id)sender{[NSApp terminate:nil];}
-(NSApplicationTerminateReply)applicationShouldTerminate:(NSApplication*)app{
    if(diagnostic){note(@"Проверка Mac",@"Дождитесь окончания проверки.");return NSApplicationTerminateCancel;}
    if(capture || connecting || task || jobs.count){note(@"Слышно ещё работает",@"Завершите запись и дождитесь обработки.");return NSApplicationTerminateCancel;}
    return NSApplicationTerminateNow;
}
-(NSString*)newJob{
    NSString *dir=join(queueRoot(),[NSUUID UUID].UUIDString);
    if(!mkdirs(queueRoot()) || !privateDirectory(queueRoot()) || mkdir(dir.fileSystemRepresentation,0700))return nil;
    if(!put(join(dir,@"folder"),folder()) || !put(join(dir,@"date"),dateString())){
        cleanupJob(dir);return nil;
    }
    return dir;
}
-(void)example:(id)sender{
    if(connecting || capture)return;
    if(task){note(@"Идёт расшифровка",@"Запустите пример после завершения обработки.");return;}
    NSString *dir=[self newJob];
    NSData *sample=[NSData dataWithContentsOfFile:resource(@"example.pcm")];
    if(!dir || !sample.length || !put(join(dir,@"example"),@"1") || ![sample writeToFile:trackPath(dir,0) options:0 error:NULL]){
        if(dir)cleanupJob(dir);
        note(@"Не удалось запустить пример",@"Проверьте свободное место и состав приложения.");return;
    }
    int fd=open(trackPath(dir,1).fileSystemRepresentation,O_CREAT|O_EXCL|O_WRONLY,0600);
    BOOL ok=fd>=0 && ftruncate(fd,sample.length)==0;
    if(fd>=0)close(fd);
    if(!ok || !put(join(dir,@"ready"),[NSString stringWithFormat:@"%lu",sample.length/2])){
        cleanupJob(dir);
        note(@"Ошибка сохранения",@"Проверьте свободное место.");return;
    }
    showStrip=YES;[jobs addObject:dir];[self pump];
}
-(void)last:(id)sender{
    if(!failed.count){if(last)openFile(last);return;}
    NSString *dir=failed.firstObject;
    NSAlert *a=[NSAlert new];a.messageText=@"Восстановить запись?";
    a.informativeText=@"Текст попадёт в текущую папку встреч. Если запись прервалась, исходные фрагменты останутся в папке очереди.";
    [a addButtonWithTitle:@"Повторить"];[a addButtonWithTitle:@"Показать фрагменты"];[a addButtonWithTitle:@"Отложить"];
    NSInteger answer=[a runModal];
    if(answer==1001){openFile(dir);return;}
    if(answer!=1000){[failed removeObjectAtIndex:0];[failed addObject:dir];return;}
    if(!privateDirectory(dir)){note(@"Папка очереди недоступна",@"Проверьте доступ к записи.");return;}
    if(!exists(join(dir,@"ready"))){
        int64_t frames=recoveryLength(trackSize(trackPath(dir,0)),trackSize(trackPath(dir,1)));
        if(!frames || !put(join(dir,@"partial"),@"1") ||
           !put(join(dir,@"ready"),[NSString stringWithFormat:@"%lld",(long long)frames])){
            note(@"Не удалось восстановить звук",@"Проверьте наличие фрагментов и место на диске.");return;
        }
    }
    if(!put(join(dir,@"folder"),folder())){note(@"Ошибка доступа",@"Не удалось обновить папку.");return;}
    [failed removeObjectAtIndex:0];showStrip=YES;[jobs addObject:dir];[self pump];
}
-(BOOL)stalled{return task && currentTime()-lastUpdate>=90;}
-(NSString*)phase{
    if([self stalled])return @"Нет обновлений 90 с";
    return percent==0?@"Загрузка модели":percent<50?@"Собеседники":percent<99?@"Микрофон":@"Сохранение";
}
-(void)pollProgress{
    double now=currentTime();
    if(!task || now<nextPoll)return;
    nextPoll=now+.6;
    NSString *event=readText(join(taskJob,@"progress"));
    if(!event.length || [event isEqualToString:lastEvent])return;
    char *end=NULL;
    const char *s=event.UTF8String;
    long v=strtol(s,&end,10);
    if(end==s || *end!=':' || v<percent || v>99)return;
    lastEvent=event;lastUpdate=now;
    if(v!=percent){
        percent=(int)v;
        if(!capture)item.button.title=[NSString stringWithFormat:@"  %d%%",percent];
    }
}
-(void)drawProgress{
    BOOL late=[self stalled];
    stageLabel.stringValue=task?(late?[self phase]:@"Расшифровка"):failedTask?@"Ошибка обработки":@"Текст сохранён";
    stageLabel.textColor=(late || failedTask)?rgb(0xd88020,1):[NSColor labelColor];
    percentLabel.stringValue=[NSString stringWithFormat:@"%d %%",percent];
    NSRect f=fill.frame;f.size.width=225*percent/100.;fill.frame=f;
    if(!task)detailLabel.stringValue=failedTask?@"Аудио сохранено · открыть ↗":partialResult?@"Возможны пропуски · открыть ↗":failed.count?@"Есть ошибки · открыть ↗":@"Готово · открыть панель ↗";
    else if(late)detailLabel.stringValue=@"Обработка ещё не завершена";
    else detailLabel.stringValue=jobs.count?[NSString stringWithFormat:@"%@  ·  ждут %lu",[self phase],jobs.count]:[self phase];
}
-(void)progressPanel{
    if(page!=3){
        [self layout:3 width:355 height:83];
        [self image:@"Logo.png" frame:NSMakeRect(16,25,33,33)];
        stageLabel=[self label:@"" frame:NSMakeRect(61,46,174,24) size:15 weight:.3];
        percentLabel=[self label:@"" frame:NSMakeRect(234,46,59,24) size:15 weight:.32];
        percentLabel.alignment=NSTextAlignmentCenter;
        [self block:NSMakeRect(61,40,225,5) color:rgb(0x8383cb,.2)];
        fill=[self block:NSMakeRect(61,40,0,5) color:rgb(0x7253ff,1)];
        detailLabel=[self label:@"" frame:NSMakeRect(61,11,225,23) size:12 weight:0];
        detailLabel.textColor=[NSColor secondaryLabelColor];
        [self button:@"↗" frame:NSMakeRect(300,22,39,39) action:@selector(home:) tone:0];
    }
    [self drawProgress];
    [window orderFront:nil];
}
-(void)ensureTimer{
    if(!timer)timer=[NSTimer scheduledTimerWithTimeInterval:.12 repeats:YES block:^(NSTimer *t){[self tick];}];
}
-(void)pump{
    if(task || capture || connecting || !jobs.count){[self refresh];return;}
    taskJob=jobs.firstObject;[jobs removeObjectAtIndex:0];
    unlink(join(taskJob,@"progress").fileSystemRepresentation);
    lastEvent=nil;percent=0;failedTask=NO;partialResult=NO;lastUpdate=currentTime();nextPoll=hideAt=0;
    task=[NSTask new];
    if(showStrip)[self progressPanel];
    showStrip=NO;
    task.executableURL=[NSURL fileURLWithPath:[NSBundle mainBundle].executablePath];
    task.currentDirectoryURL=[NSURL fileURLWithPath:[NSBundle mainBundle].resourcePath];
    task.arguments=@[@"--recognize",taskJob];
    __weak App *owner=self;
    task.terminationHandler=^(NSTask *worker){
        int code=worker.terminationStatus;
        onUI(^{[owner finished:code];});
    };
    NSError *err=nil;
    if(![task launchAndReturnError:&err]){[self finished:4];return;}
    summary=@"Обработка на этом Mac";[self updateIcon];[self refresh];[self ensureTimer];
}
-(void)finished:(int)code{
    NSString *path=readText(join(taskJob,@"done"));
    failedTask=YES;
    BOOL probeError=code==5 && exists(join(taskJob,@"example")) && exists(join(taskJob,@"diagnostic"));
    if(!code && [path hasSuffix:@".md"] && trackSize(path)>0){
        failedTask=NO;percent=100;
        last=path;
        NSString *mask=readText(join(taskJob,@"channels"));
        summary=[mask isEqualToString:@"1"]?@"Готово · распознан только звук Mac":[mask isEqualToString:@"2"]?@"Готово · распознан только микрофон":@"Текст сохранён";
        partialResult=exists(join(taskJob,@"partial"));
        if(!partialResult){
            for(int i=0;i<2;i++)unlink(trackPath(taskJob,i).fileSystemRepresentation);
            if(exists(trackPath(taskJob,0)) || exists(trackPath(taskJob,1)))summary=@"Текст сохранён · остались аудиофайлы";
            else cleanupJob(taskJob);
        }else summary=@"Возможны пропуски · аудио сохранено";
    }else{
        [failed addObject:taskJob];
        summary=probeError?[NSString stringWithFormat:@"Сбой проверки звука · %@",readText(join(taskJob,@"diagnostic")) ?: @"Core Media"]:code==2?@"Речь не найдена · аудио сохранено":code==3?@"Проверьте папку · аудио сохранено":@"Ошибка обработки · аудио сохранено";
    }
    if(probeError)note(@"Не удалось проверить звук",summary);
    task=nil;taskJob=nil;[self updateIcon];[self pump];
    if(page==3 && probeError && !task)[self home:nil];
    if(page==3 && !task && !failedTask && !partialResult && !failed.count){
        hideAt=currentTime()+5;[self ensureTimer];
    }
}
#include "CheckPanel.inc"
-(void)record:(id)sender{[self start:NO];}
-(void)test:(id)sender{[self start:YES];}
-(void)start:(BOOL)test{
    if(connecting || capture || stopping)return;
    testing=test;job=test?nil:[self newJob];
    if(!test && !job){note(@"Нет доступа к папке",@"Проверьте место на диске.");return;}
    if(!testing)[window orderOut:nil];
    connecting=YES;capture=[Capture new];capture.job=job;[self refresh];
    [capture begin:^(NSString *error){
        onUI(^{
            self->connecting=NO;
            if(error){self->capture.failure=error;[self stop:nil];return;}
            [self widget];[self ensureTimer];[self updateIcon];
        });
    }];
}
-(void)widget{
    if(!testing){[window orderOut:nil];[NSApp deactivate];}
    [self layout:2 width:350 height:testing?193:99];
    int dy=testing?94:0;
    dot=[self block:NSMakeRect(20,dy+56,11,11) color:rgb(testing?0x008e87:0xff375f,1)];
    timeLabel=[self label:@"00:00:00" frame:NSMakeRect(40,dy+44,111,32) size:21 weight:.28];
    timeLabel.font=[NSFont monospacedDigitSystemFontOfSize:21 weight:.28];
    for(int i=0;i<2;i++){
        NSRect f=NSMakeRect(149,dy+65-i*13,73,6);
        [self block:f color:rgb(0x838da7,.26)];
        meter[i]=[self block:f color:rgb(i?0x0ca997:0x6750ff,1)];
    }
    pauseButton=[self button:@"Ⅱ" frame:NSMakeRect(237,dy+41,42,42) action:@selector(pause:) tone:0];
    pauseButton.hidden=testing;
    [self button:testing?@"Готово":@"■" frame:NSMakeRect(testing?235:288,dy+41,testing?98:42,42) action:@selector(stop:) tone:testing?1:2];
    alert=[self label:@"" frame:NSMakeRect(13,dy+9,324,25) size:12 weight:0];alert.alignment=NSTextAlignmentCenter;
    if(!testing){
        [self button:@"⌃" frame:NSMakeRect(309,8,27,25) action:@selector(toggle:) tone:0].toolTip=@"Скрыть панель";
        alert.frame=NSMakeRect(12,9,292,25);
    }
    if(testing){
        [self label:@"Фиолетовый — звук Mac, бирюзовый — голос." frame:NSMakeRect(20,70,315,27) size:13 weight:.18];
        device=[self label:capture.mic frame:NSMakeRect(20,42,314,26) size:12 weight:0];
        [self label:@"Аудио не сохраняется. Тест длится 30 секунд." frame:NSMakeRect(20,11,318,27) size:12 weight:0];
    }
    heard[0]=heard[1]=levels[0]=levels[1]=nextDeviceCheck=0;
    if(testing)[self reveal];
}
-(void)pause:(id)sender{
    if(stopping || !capture)return;
    [capture flipPause];pauseButton.title=capture.paused?@"▶":@"Ⅱ";
    dot.layer.backgroundColor=rgb(capture.paused?0xf78c20:0xff375f,1).CGColor;[self updateIcon];
}
-(void)stop:(id)sender{
    if(stopping || !capture || connecting)return;
    stopping=YES;alert.stringValue=@"Завершаем…";
    [capture finish:^(int64_t n){
        NSString *failure=self->capture.failure;
        if(self->job && self->capture.gap && !put(join(self->job,@"partial"),@"1") && !failure)
            failure=@"Не удалось отметить пропуски звука. Проверьте свободное место.";
        if(self->checkingDevices){
            self->checkingDevices=NO;
            NSString *log=[self->autoLog stringByAppendingString:[self->capture testSummary]];
            self->checkStatus=failure?@"Сбой звука · откройте отчёт":self->capture.gap?@"Пропуски звука · откройте отчёт":
                self->heard[0] && self->heard[1]?@"Оба сигнала есть · отчёт готов":@"Проверьте сигналы · отчёт готов";
            if(!put(reportFile(self->checkDir),log))self->checkStatus=@"Не удалось обновить отчёт";
            self->capture=nil;self->stopping=NO;[self updateIcon];[self checkPanel];
            if(failure)note(@"Тест остановлен",failure);
            return;
        }
        self->capture=nil;self->stopping=NO;
        if(self->job){
            if(!failure && n>0 && put(join(self->job,@"ready"),[NSString stringWithFormat:@"%lld",(long long)n]))
                [self->jobs addObject:self->job];
            else if(n>0){
                [self->failed addObject:self->job];
                if(!failure)failure=@"Не удалось сохранить завершённую запись.";
            }else cleanupJob(self->job);
        }
        self->job=nil;[self updateIcon];
        if(!failure && !self->testing && (self->task || self->jobs.count)){
            if(self->task){[self progressPanel];[self ensureTimer];}else self->showStrip=YES;
        }else [self home:nil];
        [self pump];
        if(failure)note(@"Захват остановлен",failure);
    }];
}
-(void)tick{
    if(!capture && !task){
        if(hideAt>0 && currentTime()<hideAt)return;
        if(page==3 && hideAt>0){[window orderOut:nil];hideAt=0;}
        [timer invalidate];timer=nil;return;
    }
    if(!capture && currentTime()<nextPoll)return;
    [self pollProgress];
    if(!capture){[self refresh];return;}
    if(connecting || stopping)return;
    double t=capture.elapsed;
    if(currentTime()>=nextDeviceCheck){
        nextDeviceCheck=currentTime()+1;
        if(!capture.failure && [capture missingStream])
            capture.failure=@"Уже 12 секунд нет данных ни с микрофона, ни с Mac. Проверьте разрешения и перезапустите «Слышно».";
        if(!capture.failure && ![[AVCaptureDevice defaultDeviceWithMediaType:AVMediaTypeAudio].uniqueID isEqualToString:capture.deviceID])
            capture.failure=@"Микрофон изменился. Начните новую запись, чтобы использовать текущий микрофон.";
    }
    if(capture.failure || (testing && t>=30)){[self stop:nil];return;}
    timeLabel.stringValue=stamp((int64_t)(t*16000));
    float raw[2];[capture readLevels:raw];
    for(int i=0;i<2;i++){
        if(raw[i]>.001f)heard[i]=t;
        levels[i]=fmax(levels[i]*.72,fmin(1,fmax(0,1+log10(raw[i]+1e-8)/3)));
        NSRect f=meter[i].frame;f.size.width=73*levels[i];meter[i].frame=f;
    }
    double timeout=testing?3:25;
    alert.stringValue=capture.paused?@"Пауза · звук не сохраняется":
        capture.warning?capture.warning:
        t-heard[1]>timeout?@"Не слышно микрофон":t-heard[0]>timeout?@"Нет звука Mac":
        testing?(heard[0]&&heard[1]?@"Оба сигнала есть":@"Включите видео и скажите пару слов"):@"Звук Mac   ·   Микрофон";
}
@end

static App *controller;
int main(int argc,char **argv){
    @autoreleasepool{
        if(argc==3 && !strcmp(argv[1],"--diagnose"))return runDiagnostics([NSString stringWithUTF8String:argv[2]]);
        if(argc==2 && !strcmp(argv[1],"--check-audio"))return checkCoreMedia()?5:0;
        if(argc==3 && !strcmp(argv[1],"--recognize"))return recognize([NSString stringWithUTF8String:argv[2]]);
        NSApplication *app=[NSApplication sharedApplication];
        [app setActivationPolicy:NSApplicationActivationPolicyAccessory];
        controller=[App new];app.delegate=controller;[app run];return 0;
    }
}
