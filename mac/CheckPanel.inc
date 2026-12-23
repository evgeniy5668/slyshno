-(void)checkPanel{
    [self layout:4 width:380 height:367];
    [self image:@"Logo.png" frame:NSMakeRect(23,307,37,37)];
    [self label:@"Проверка Mac" frame:NSMakeRect(70,302,210,41) size:23 weight:.35];
    NSButton *back=[self button:@"Назад" frame:NSMakeRect(280,310,78,33) action:@selector(home:) tone:0];
    back.enabled=!diagnostic;
    [self label:diagnostic?@"Проверяем звук и распознавание…":checkStatus
          frame:NSMakeRect(24,245,335,48) size:16 weight:.3];
    [self label:diagnostic?@"Встроенный пример. Доступ к микрофону не нужен. Можно подождать в другом окне.":
        @"Для проверки устройств включите запись из инструкции и скажите пару слов в наушниках. Тест длится до 30 секунд."
          frame:NSMakeRect(24,180,333,65) size:13 weight:0];
    NSButton *sound=[self button:@"Тест звука" frame:NSMakeRect(22,132,161,42) action:@selector(testDevices:) tone:1];
    NSButton *report=[self button:@"Открыть отчёт" frame:NSMakeRect(191,132,165,42) action:@selector(viewReport:) tone:0];
    NSButton *example=[self button:@"Пример" frame:NSMakeRect(22,87,161,35) action:@selector(example:) tone:0];
    [self button:@"Инструкция" frame:NSMakeRect(191,87,165,35) action:@selector(guide:) tone:0];
    sound.enabled=example.enabled=report.enabled=!diagnostic;
    [self label:@"В отчёте только результаты и технические данные. Звук теста не сохраняется. Отправки нет."
          frame:NSMakeRect(24,14,334,57) size:12 weight:0];
    [self reveal];
}
-(void)viewReport:(id)sender{
    if(exists(reportFile(checkDir)))openFile(reportFile(checkDir));
    else note(@"Отчёт не найден",@"Запустите проверку повторно.");
}
-(void)testDevices:(id)sender{
    if(diagnostic || capture || connecting || stopping)return;
    checkingDevices=YES;
    [self start:YES];
}
-(void)checkFinished:(int)code{
    [checkTimeout invalidate];checkTimeout=nil;
    diagnostic=nil;
    NSString *file=reportFile(checkDir);
    NSString *log=readText(file) ?: checkHeader();
    BOOL passed=code==0 && [log hasSuffix:@"Автопроверка · OK · код 0\n"];
    checkStatus=passed?@"Автопроверка пройдена":@"Есть замечания · откройте отчёт";
    autoLog=[log stringByAppendingString:[NSString stringWithFormat:@"Процесс · код %d · %.1f с\n",code,currentTime()-checkStarted]];
    NSString *registration=panelKey?@"зарегистрировано":keyProblem?@"недоступно":@"выключено";
    autoLog=[autoLog stringByAppendingString:[NSString stringWithFormat:@"Сочетание панели · %@\n",registration]];
    if(!put(file,[autoLog stringByAppendingString:@"Тест устройств ещё не запускался.\n"]))
        checkStatus=@"Не удалось записать отчёт";
    [self checkPanel];
}
-(void)diagnose:(id)sender{
    if(diagnostic || capture || connecting || stopping)return;
    if(task || jobs.count){note(@"Идёт расшифровка",@"Дождитесь её завершения.");return;}
    NSString *identifier=[NSUUID UUID].UUIDString;
    checkDir=join(checkFolder(),identifier);
    if(!mkdirs(checkFolder()) || !privateDirectory(checkFolder()) || mkdir(checkDir.fileSystemRepresentation,0700)){
        note(@"Не удалось создать отчёт",@"Проверьте свободное место на Mac.");return;
    }
    checkStarted=currentTime();
    diagnostic=[NSTask new];
    diagnostic.executableURL=[NSURL fileURLWithPath:[NSBundle mainBundle].executablePath];
    diagnostic.arguments=@[@"--diagnose",identifier];
    __weak App *owner=self;
    diagnostic.terminationHandler=^(NSTask *process){
        int code=process.terminationStatus;
        onUI(^{[owner completeCheck:process code:code];});
    };
    [self checkPanel];
    if(![diagnostic launchAndReturnError:NULL]){[self checkFinished:-1];return;}
    checkTimeout=[NSTimer scheduledTimerWithTimeInterval:120 repeats:NO block:^(NSTimer *t){
        [owner timeoutCheck];
    }];
}
-(void)timeoutCheck{
    if(diagnostic && diagnostic.running)[diagnostic terminate];
}
-(void)completeCheck:(NSTask*)process code:(int)code{
    if(process==diagnostic)[self checkFinished:code];
}
