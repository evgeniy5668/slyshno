-(NSString*)shortcutName{
    if(!panelKey)return @"Назначить";
    return [NSString stringWithFormat:@"%@%@%@%@ %c",
        modifiers&PanelCtrl?@"⌃":@"",modifiers&PanelOption?@"⌥":@"",
        modifiers&PanelShift?@"⇧":@"",modifiers&PanelCmd?@"⌘":@"",panelLetter(keyCode)];
}
-(BOOL)registerKey:(unsigned)key mods:(unsigned)mods{
    if(!handler || !validPanelKey(key,mods))return NO;
    if(panelKey && key==keyCode && mods==modifiers)return YES;
    EventHotKeyRef proposed=NULL;
    EventHotKeyID token={PanelSignature,generation+1};
    if(RegisterEventHotKey(key,mods,token,GetApplicationEventTarget(),0,&proposed))return NO;
    if(panelKey && UnregisterEventHotKey(panelKey)){
        UnregisterEventHotKey(proposed);return NO;
    }
    panelKey=proposed;generation=token.id;keyCode=key;modifiers=mods;
    return YES;
}
-(void)setupShortcut{
    EventTypeSpec spec={kEventClassKeyboard,kEventHotKeyReleased};
    if(InstallEventHandler(GetApplicationEventTarget(),panelReleased,1,&spec,(__bridge void*)self,&handler)){
        keyProblem=YES;return;
    }
    NSString *stored=[[NSUserDefaults standardUserDefaults] stringForKey:@"panelShortcut"];
    if([stored isEqualToString:@"off"])return;
    unsigned key=DefaultPanelKey,mods=PanelCmd|PanelShift;
    if(stored)parsePanelKey(stored.UTF8String,&key,&mods);
    keyProblem=![self registerKey:key mods:mods];
    if(keyProblem)summary=@"Сочетание занято · выберите другое в настройках";
}
-(void)applicationWillTerminate:(NSNotification*)notification{
    if(panelKey)UnregisterEventHotKey(panelKey);
    if(handler)RemoveEventHandler(handler);
}
-(void)panelPressed:(unsigned)identifier{
    if(!panelKey || identifier!=generation || currentTime()<ignoreShortcutUntil)return;
    if(window.keyHandler){[self stopEditingKey];return;}
    [self toggle:nil];
}
-(void)stopEditingKey{
    window.keyHandler=nil;
    keyButton.title=[self shortcutName];
    keyHint.stringValue=keyProblem?@"Сочетание недоступно. Назначьте другое.":@"Нажмите на сочетание, чтобы изменить его.";
}
-(void)disableKey:(id)sender{
    if(panelKey && UnregisterEventHotKey(panelKey)){
        keyHint.stringValue=@"Не удалось отключить сочетание.";return;
    }
    if(keyProblem)summary=nil;
    panelKey=NULL;keyProblem=NO;
    [[NSUserDefaults standardUserDefaults] setObject:@"off" forKey:@"panelShortcut"];
    [self stopEditingKey];
}
-(void)serviceHelp:(id)sender{
    [self stopEditingKey];
    note(@"Запуск после «Выхода»",@"Откройте «Системные настройки → Клавиатура → Сочетания клавиш → Службы». Найдите «Открыть Слышно» и назначьте клавиши. Для одного сочетания во всех режимах отключите «Вызов панели» и используйте службу. Если службы нет, см. инструкцию.");
}
-(void)editKey:(id)sender{
    if(window.keyHandler){[self stopEditingKey];return;}
    keyButton.title=@"Нажмите клавиши";
    keyHint.stringValue=@"⌘ или ⌃ + ещё один модификатор + буква или цифра. Esc для отмены.";
    __weak App *owner=self;
    window.keyHandler=^(NSEvent *event){[owner acceptKey:event];};
}
-(void)acceptKey:(NSEvent*)event{
    if(event.isARepeat)return;
    unsigned key=event.keyCode,mods=panelModifiers(event.modifierFlags);
    if(key==53){[self stopEditingKey];return;}
    if(!validPanelKey(key,mods)){
        keyHint.stringValue=@"Например, ⌃ ⇧ S. Используйте две клавиши из ⌘ ⌃ ⌥ ⇧, включая ⌘ или ⌃.";return;
    }
    if(![self registerKey:key mods:mods]){
        keyHint.stringValue=@"Сочетание занято или недоступно. Попробуйте другое или нажмите Esc.";return;
    }
    NSString *value=[NSString stringWithFormat:@"%u:%u",key,mods];
    [[NSUserDefaults standardUserDefaults] setObject:value forKey:@"panelShortcut"];
    if(keyProblem)summary=nil;
    ignoreShortcutUntil=currentTime()+.65;
    keyProblem=NO;[self stopEditingKey];
    keyHint.stringValue=@"Сохранено. Сочетание показывает и скрывает панель.";
}
