using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("2.3.1.0")]
partial class Shell : Forms.NativeWindow {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Base=AppDomain.CurrentDomain.BaseDirectory;
    static string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Slyshno");
    string config=Path.Combine(Data,"settings");
    System.Drawing.Icon normalIcon,recordIcon;
    void Layout(string name){
        Get<FrameworkElement>("Setup").Visibility=name=="Home"?Visibility.Visible:Visibility.Collapsed;
        Get<TextBlock>("Word").Text=name=="Settings"?"Настройки":"Слышно";
    }
    bool installed=File.Exists(Path.Combine(Base,"installed"));
    string project;
    string previousMic,change;
    DateTime changeUntil;
    Window window;
    Forms.NotifyIcon tray;
    Jobs jobs;
    Recorder rec;
    DispatcherTimer timer=new DispatcherTimer();
    bool hot,exit,session,returnToTray,editingKey,panelRegistered;
    int panelKey,registration=2;
    string KeyFile {get{return Path.Combine(Data,"panel.key");}}
    static bool ValidKey(int packed){
        int mods=packed>>8,key=packed&255;
        return (mods==3 || mods==6 || mods==7) && !(mods==3 && key=='R') &&
            ((key>='A' && key<='Z') || (key>='0' && key<='9'));
    }
    string KeyName(){
        if(panelKey==0)return "Назначить";
        int mods=panelKey>>8;
        return "Ctrl + "+((mods&1)!=0?"Alt + ":"")+((mods&4)!=0?"Shift + ":"")+(char)(panelKey&255);
    }
    bool RegisterPanel(int id,int packed){
#if TRAYTEST
        return true;
#else
        return RegisterHotKey(Handle,id,(uint)(0x4000|(packed>>8)),(uint)(packed&255));
#endif
    }
    void ResetEditor(){
        editingKey=false;
        Get<Button>("Shortcut").Content=KeyName();
        Get<TextBlock>("KeyHint").Text=panelKey!=0 && !panelRegistered?"Сочетание занято. Выберите другое.":"Ctrl + Alt + R начинает и завершает запись.";
    }
    void ChangeKey(int value){
        if(value!=0 && !ValidKey(value)){
            Get<TextBlock>("KeyHint").Text="Нужны Ctrl + Alt или Ctrl + Shift и буква или цифра. Ctrl + Alt + R занято записью.";return;
        }
        if(value==panelKey && panelRegistered){ResetEditor();return;}
        int next=registration==2?3:2;
        if(value!=0 && !RegisterPanel(next,value)){
            Get<TextBlock>("KeyHint").Text="Сочетание занято. Попробуйте другое или нажмите Esc.";return;
        }
        try{
            File.WriteAllText(KeyFile+".tmp",value.ToString(),System.Text.Encoding.ASCII);
            if(File.Exists(KeyFile))File.Replace(KeyFile+".tmp",KeyFile,null);else File.Move(KeyFile+".tmp",KeyFile);
        }catch{if(value!=0)UnregisterHotKey(Handle,next);throw;}
        if(panelRegistered)UnregisterHotKey(Handle,registration);
        registration=next;panelRegistered=value!=0;panelKey=value;ResetEditor();
        Get<TextBlock>("KeyHint").Text="Сочетание сохранено.";
    }
    void TogglePanel(){
        if(editingKey){ResetEditor();return;}
        if(window!=null && window.IsVisible)Hide();else Open();
    }
    DateTime idleSince=DateTime.UtcNow;
    string appPath=Path.Combine(Base,"Слышно.exe");
    string page;
    DateTime deadline,stripUntil;
    void DrawStrip(int percent,string stage,string detail,bool warn){
        Get<TextBlock>("Stage").Text=stage;
        Get<TextBlock>("Stage").Foreground=warn?Brushes.SaddleBrown:window.Foreground;
        Get<TextBlock>("Percent").Text=percent+" %";
        Get<TextBlock>("Detail").Text=detail;
        Get<Border>("Fill").Width=230*percent/100.0;
    }
    T Get<T>(string name){return (T)window.FindName(name);}
    void Bind(string name,Action action){Get<Button>(name).Click+=delegate{Safe(action);};}
    void Safe(Action action){
        try{action();}catch(Exception e){MessageBox.Show(e.Message,"Слышно",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    void Notify(string msg){
        tray.ShowBalloonTip(5000,"Слышно",msg,Forms.ToolTipIcon.Info);
    }
    void Show(string name){
        page=name;Layout(name);
        foreach(var id in new[]{"Settings","Home","Live","Strip","Header"})
            Get<FrameworkElement>(id).Visibility=(name==id || (id=="Header" && name!="Live" && name!="Strip"))?Visibility.Visible:Visibility.Collapsed;
        Refresh();
        window.Show();window.UpdateLayout();
        var area=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        var dpi=PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
        Get<ScrollViewer>("Settings").MaxHeight=Math.Max(160,area.Height*dpi.M22-160);
        window.UpdateLayout();
        var corner=dpi.Transform(new Point(area.Right,area.Bottom));
        window.Left=corner.X-window.ActualWidth-4;
        window.Top=Math.Max(area.Top*dpi.M22,corner.Y-window.ActualHeight-38);
        if(name!="Strip")window.Activate();
    }
    void Refresh(){
        if(page=="Strip"){
            bool failed=!jobs.Busy && jobs.Error;
            DrawStrip(jobs.Progress,jobs.Busy?(jobs.Stalled?jobs.Stage:"Расшифровка"):failed?"Ошибка обработки":"Текст сохранён",
                jobs.Busy?(jobs.Stalled?"Обработка ещё не завершена":jobs.Stage+(jobs.Waiting>0?"  ·  ждут "+jobs.Waiting:"")):
                failed?"Аудио сохранено · открыть ↗":jobs.Failed.Count>0?"Есть ошибки · открыть ↗":"Готово · открыть панель ↗",
                failed || jobs.Stalled);
        }
        Get<TextBlock>("State").Text=jobs.Status;
        Get<ProgressBar>("Progress").Visibility=jobs.Busy?Visibility.Visible:Visibility.Collapsed;
        Get<ProgressBar>("Progress").Value=jobs.Progress;
        Get<System.Windows.Shapes.Ellipse>("StateDot").Fill=jobs.Failed.Count>0?Brushes.DarkOrange:jobs.Busy?Brushes.MediumSlateBlue:Brushes.Teal;
        var retry=Get<Button>("Retry");
        retry.Visibility=jobs.Failed.Count==0?Visibility.Collapsed:Visibility.Visible;
        if(jobs.Failed.Count>0)retry.Content="Восстановить  ·  "+new string(Path.GetFileName(jobs.Failed[0]).Take(19).ToArray());
        tray.Text=rec!=null && rec.Job!=null?"Слышно · запись":"Слышно · "+jobs.Status;
    }
    void Settings(){
        EnsurePanel();
        if(rec!=null)return;
        Get<TextBox>("Project").Text=project==null?Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments):project;
        var auto=Get<CheckBox>("Auto");
        auto.Visibility=installed?Visibility.Visible:Visibility.Collapsed;
        if(installed)auto.IsChecked=Registry.GetValue(@"HKEY_CURRENT_USER\"+Run,"Slyshno",null)!=null;
        ResetEditor();Show("Settings");
        Scan();
    }
    void Scan(){
        if(rec!=null)return;
        for(int i=0;i<2;i++){
            var label=Get<TextBlock>(i==0?"Out":"Mic");
            try {label.Text=Endpoint.Default(i).Name;}
            catch(Exception){label.Text="Ожидание устройства Windows";}
            label.ToolTip=label.Text;
        }
    }
    void Save(){
        if(rec!=null)return;
        string folder=Get<TextBox>("Project").Text.Trim();
        if(!Directory.Exists(folder) || !Path.IsPathRooted(folder))throw new IOException("Выберите доступную папку.");
        folder=Path.GetFullPath(folder);
        Directory.CreateDirectory(Path.Combine(folder,"Meetings"));
        File.WriteAllText(config+".tmp",folder);
        if(File.Exists(config))File.Replace(config+".tmp",config,null);else File.Move(config+".tmp",config);
        project=folder;
        if(installed)using(var key=Registry.CurrentUser.CreateSubKey(Run)){
            if(Get<CheckBox>("Auto").IsChecked==true)key.SetValue("Slyshno","\""+appPath+"\"");
            else key.DeleteValue("Slyshno",false);
        }
        ResetEditor();Show("Home");
    }
    void Check(){
        if(rec!=null){rec.Stop=true;return;}

        deadline=DateTime.UtcNow.AddSeconds(30);
        rec=new Recorder();rec.Start(null);
        Get<Button>("Check").Content="Завершить проверку";
        Get<Button>("Save").IsEnabled=false;
        timer.Interval=TimeSpan.FromMilliseconds(90);
    }
    void Toggle(){
        EnsurePanel();
        if(rec!=null){if(rec.Job!=null)rec.Stop=true;return;}
        if(project==null){Settings();return;}
        if(page=="Settings" && window.IsVisible)return;
        foreach(var id in new[]{"A","B"})
            foreach(Border bar in Get<StackPanel>(id).Children)bar.Height=2;
        string job=jobs.Begin(project);
        rec=new Recorder();previousMic=null;change=null;rec.Start(job);
        timer.Interval=TimeSpan.FromMilliseconds(100);
        Get<TextBlock>("Time").Text="--:--:--";
        Get<TextBlock>("Warning").Visibility=Visibility.Collapsed;
        Pause(false);
        tray.Icon=recordIcon;tray.Text="Слышно · запись";
        window.Hide();idleSince=DateTime.UtcNow;
    }
    void Pause(bool pause){
        rec.Paused=pause;
        var button=Get<Button>("Pause");
        Get<System.Windows.Shapes.Path>("PauseGlyph").Data=Geometry.Parse(pause?"M0 0L13 8L0 16Z":"M0 0H4V15H0Z M9 0H13V15H9Z");
        button.ToolTip=pause?"Продолжить":"Пауза";
        Get<System.Windows.Shapes.Ellipse>("Dot").Fill=pause?Brushes.DarkOrange:Brushes.Crimson;
    }
    void Hide(){
        if(editingKey)ResetEditor();
        if(rec!=null && rec.Job==null)rec.Stop=true;
        window.Hide();idleSince=DateTime.UtcNow;
    }
    void Open(){
        EnsurePanel();
        if(rec!=null)Show(rec.Job==null?"Settings":"Live");
        else if(project==null)Settings();else Show("Home");
    }
    void Wave(string name,double level){
        var bars=Get<StackPanel>(name).Children;
        for(int i=1;i<bars.Count;i++)((Border)bars[i-1]).Height=((Border)bars[i]).Height;
        ((Border)bars[bars.Count-1]).Height=2+12*level;
    }
    void Tick(){
        if(window==null)return;
        if(session){
            if(rec!=null || jobs.Busy || window.IsVisible)idleSince=DateTime.UtcNow;
            else if((DateTime.UtcNow-idleSince).TotalSeconds>18){
                returnToTray=true;Quit();return;
            }
        }
        if(rec==null && window.IsVisible && page=="Settings")Scan();
        if(rec!=null){
            bool test=rec.Job==null;
            if(test && DateTime.UtcNow>deadline)rec.Stop=true;
            for(int i=0;i<2;i++){
                string device=rec.Inputs[i].Name;
                if(test){
                    var label=Get<TextBlock>(i==0?"Out":"Mic");
                    label.Text=device;label.ToolTip=device;
                }else {
                    Get<StackPanel>(i==0?"A":"B").ToolTip=device;
                    if(i==1 && rec.Inputs[i].Warning=="" && device!="Поиск устройства…"
                        && previousMic!=device){
                        change=(previousMic==null?"Микрофон · ":"Смена микрофона · ")+device;
                        changeUntil=DateTime.UtcNow.AddSeconds(previousMic==null?5:12);
                        if(previousMic!=null)Notify(change);
                        previousMic=device;
                    }
                }
                string name=test?(i==0?"OutMeter":"MicMeter"):(i==0?"A":"B");
                double level=rec.Finished?0:Math.Max(0,Math.Min(1,1+Math.Log10(rec.Inputs[i].Level+1e-8)/3));
                if(test)Get<Border>(name).Width=352*level;
                else Wave(name,rec.Paused?0:level);
            }
            if(!test && rec.Started){
                var time=TimeSpan.FromSeconds(rec.Samples/16000);
                Get<TextBlock>("Time").Text=time.ToString(@"hh\:mm\:ss");
                var warning=Get<TextBlock>("Warning");
                warning.Text=rec.Paused?"Пауза · звук не сохраняется":
                    rec.Inputs[1].Warning!=""?rec.Inputs[1].Warning:
                    rec.Inputs[0].Warning!=""?rec.Inputs[0].Warning:
                    change!=null && DateTime.UtcNow<changeUntil?change:
                    rec.Samples-rec.Inputs[1].LastSound>480000?"Нет сигнала микрофона более 30 с":
                    rec.Samples-rec.Inputs[0].LastSound>480000?"Нет сигнала с выхода более 30 с":
                    rec.Inputs.Any(x=>x.Gap)?"Обнаружен разрыв звука":"";
                warning.Visibility=warning.Text==""?Visibility.Collapsed:Visibility.Visible;
            }
            if(rec.Finished){
                var old=rec;rec=null;tray.Icon=normalIcon;
                timer.Interval=TimeSpan.FromMilliseconds(900);
                if(test){
                    Get<Button>("Check").Content="Проверить звук";
                    Get<Button>("Save").IsEnabled=true;
                }else{
                    if(old.Error==null){
                        jobs.Add(old.Job);
                        Show("Strip");
                    }else window.Hide();
                    idleSince=DateTime.UtcNow;
                    if(old.Error!=null){
                        if(Directory.GetFiles(old.Job,"*.pcm").Length>0)jobs.Failed.Add(old.Job);
                        else {File.Delete(Path.Combine(old.Job,"info"));Directory.Delete(old.Job);}
                    }
                }
                if(old.Error!=null)MessageBox.Show(old.Error,"Слышно · звук остановлен");
            }
        }
        jobs.Tick(rec!=null);
        if(jobs.Notice!=null){
            if(jobs.Error)jobs.Last=null;
            stripUntil=DateTime.UtcNow.AddSeconds(5);
            Refresh();Notify(jobs.Notice);jobs.Notice=null;
        }
        if(page=="Strip" && window.IsVisible && !jobs.Busy && !jobs.Error &&
            jobs.Failed.Count==0 && DateTime.UtcNow>=stripUntil)Hide();
        if(window.IsVisible && page=="Home" || jobs.Busy || (rec==null && tray.Text!="Слышно · "+jobs.Status))Refresh();
    }
    void Retry(){
        if(jobs.Failed.Count==0)return;
        string path=jobs.Failed[0];
        string info=Path.Combine(path,"info");
        var details=File.ReadAllLines(info);
        var answer=MessageBox.Show("Повторить обработку в папку проекта?\n"+details[0]+
            "\n\nДа — повторить. Нет — выбрать другую папку. Отмена — отложить.\nАудио прерванной записи останется на диске.",
            "Слышно",MessageBoxButton.YesNoCancel);
        if(answer==MessageBoxResult.Cancel){jobs.Failed.RemoveAt(0);jobs.Failed.Add(path);}
        else {
            if(answer==MessageBoxResult.No)using(var dialog=new Forms.FolderBrowserDialog()){
                if(dialog.ShowDialog()!=Forms.DialogResult.OK)return;
                details[0]=dialog.SelectedPath;
                File.WriteAllLines(info+".tmp",details);
                File.Replace(info+".tmp",info,null);
            }
            jobs.Retry(path);Show("Strip");
        }
        Refresh();
    }
    void Quit(){
        if(rec!=null || jobs.Busy){MessageBox.Show("Завершите запись и дождитесь обработки.","Слышно");return;}
        exit=true;
        UnregisterHotKey(Handle,1);
        if(panelRegistered)UnregisterHotKey(Handle,registration);
        DestroyHandle();
        tray.Dispose();normalIcon.Dispose();recordIcon.Dispose();timer.Stop();
        if(window!=null)window.Close();
        Application.Current.Shutdown();
    }
    public void Init(bool preview){
        if(preview){EnsurePanel();Preview();return;}
        jobs=new Jobs(Path.Combine(Data,"Queue"));
        if(File.Exists(config)){var p=File.ReadAllLines(config);if(p.Length==3 || p.Length==1)project=p[p.Length-1];}
        normalIcon=System.Drawing.Icon.ExtractAssociatedIcon(appPath);
        recordIcon=new System.Drawing.Icon(Path.Combine(Base,"Recording.ico"));
        tray=new Forms.NotifyIcon{Icon=normalIcon,Text="Слышно",Visible=true};
        tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Safe(TogglePanel);};
        tray.BalloonTipClicked+=delegate{Safe(delegate{if(jobs.Last!=null && File.Exists(jobs.Last))Process.Start(jobs.Last);else Open();});};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть",null,delegate{Safe(Open);});
        var startItem=menu.Items.Add("Начать запись",null,delegate{Safe(Toggle);});
        menu.Opening+=delegate{
            startItem.Text=rec==null?"Начать запись":"Завершить запись";
            startItem.Enabled=(rec==null || rec.Job!=null) && !(page=="Settings" && window!=null && window.IsVisible);
        };
        menu.Items.Add("Настройки",null,delegate{Safe(Settings);});
        menu.Items.Add("Фрагменты встреч",null,delegate{Safe(delegate{Process.Start(jobs.Root);});});
        menu.Items.Add("Выход",null,delegate{Safe(Quit);});
        tray.ContextMenuStrip=menu;
        CreateHandle(new Forms.CreateParams{Caption="Слышно"});
#if TRAYTEST
        hot=true;
#else
        hot=RegisterHotKey(Handle,1,0x4003,0x52);
#endif
        panelKey=3*256+'S';
        if(File.Exists(KeyFile) && (!int.TryParse(File.ReadAllText(KeyFile),out panelKey) || !ValidKey(panelKey)))panelKey=0;
        panelRegistered=panelKey!=0 && RegisterPanel(registration,panelKey);
        if(!hot)MessageBox.Show("Ctrl + Alt + R занято. Используйте кнопку в трее.","Слышно");
        timer.Interval=TimeSpan.FromMilliseconds(900);timer.Tick+=delegate{Safe(Tick);};
        if(project==null)Safe(Settings);else if(!session && jobs.Failed.Count>0)Open();
    }
    protected override void WndProc(ref Forms.Message m){
        if(m.Msg==0x312 && m.WParam.ToInt32()==registration && panelRegistered){Safe(TogglePanel);return;}
        if(m.Msg==0x312 && m.WParam.ToInt32()==1){if(!editingKey)Safe(Toggle);return;}
        if(m.Msg==0x218 && m.WParam.ToInt32()==4 && rec!=null){
            rec.Stop=true;Notify("Запись остановлена перед переходом в сон.");
        }
        base.WndProc(ref m);
    }
    void EnsurePanel(){
        if(window!=null)return;
        using(var file=File.OpenRead(Path.Combine(Base,"Panel.xaml")))window=(Window)XamlReader.Load(file);
        window.Resources["Display"]=new FontFamily(new Uri(Base).AbsoluteUri+"#Prism Display, Segoe UI");
        window.FontFamily=new FontFamily(new Uri(Base).AbsoluteUri+"#Prism Text, Segoe UI");
        window.Resources["Body"]=window.FontFamily;
        foreach(var id in new[]{"A","B"}){
            var row=Get<StackPanel>(id);
            for(int j=0;j<16;j++)row.Children.Add(new Border{Width=2,Height=2,Margin=new Thickness(1,0,1,0),
                CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Center,
                Background=id=="A"?(Brush)window.Resources["blue"]:Brushes.DarkCyan});
        }
        Get<Image>("Mark").Source=new BitmapImage(new Uri(Path.Combine(Base,"Logo.png")));
        Get<Image>("StripIcon").Source=Get<Image>("Mark").Source;
        Bind("Expand",Open);
        Get<Image>("Ribbon").Source=new BitmapImage(new Uri(Path.Combine(Base,"Glass.png")));
        if(!hot && tray!=null){Get<Button>("Start").ToolTip="Ctrl + Alt + R занято";Get<Border>("Keys").Visibility=Visibility.Collapsed;}
        var surface=Get<StackPanel>("SurfaceContent");
        surface.SizeChanged+=delegate{surface.Clip=new RectangleGeometry(new Rect(surface.RenderSize),30,30);};
        Bind("HideLive",Hide);
        Bind("Shortcut",delegate{
            if(editingKey){ResetEditor();return;}
            editingKey=true;Get<Button>("Shortcut").Content="Нажмите клавиши";
            Get<TextBlock>("KeyHint").Text="Ctrl + Alt или Ctrl + Shift и буква или цифра. Esc для отмены.";
        });
        Bind("DisableKey",delegate{ChangeKey(0);});
        window.PreviewKeyDown+=delegate(object s,System.Windows.Input.KeyEventArgs e){
            if(!editingKey)return;
            e.Handled=true;
            if(e.Key==System.Windows.Input.Key.Escape){ResetEditor();return;}
            int k=System.Windows.Input.KeyInterop.VirtualKeyFromKey(e.Key==System.Windows.Input.Key.System?e.SystemKey:e.Key);
            if(k>=160 && k<=165 || e.IsRepeat)return;
            int value=((int)System.Windows.Input.Keyboard.Modifiers<<8)|k;
            Safe(delegate{ChangeKey(value);});
        };
        window.Deactivated+=delegate{
            if(editingKey)ResetEditor();
            if(page=="Live" && rec!=null && rec.Job!=null)window.Hide();
        };
        Bind("Sound",delegate{Settings();Check();});
        timer.Start();
        window.MouseLeftButtonDown+=delegate{window.DragMove();};
        window.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(!exit){e.Cancel=true;Hide();}};
        window.KeyDown+=delegate(object s,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Escape)Hide();};
        Bind("Start",Toggle);Bind("Stop",Toggle);Bind("Pause",delegate{Pause(!rec.Paused);});
        Bind("Close",Hide);Bind("Save",Save);Bind("Setup",Settings);Bind("Check",Check);Bind("Retry",Retry);
        Bind("Browse",delegate{using(var b=new Forms.FolderBrowserDialog()){
            b.SelectedPath=Get<TextBox>("Project").Text;
            if(b.ShowDialog()==Forms.DialogResult.OK)Get<TextBox>("Project").Text=b.SelectedPath;
        }});
        Bind("Folder",delegate{Process.Start(Directory.CreateDirectory(Path.Combine(project,"Meetings")).FullName);});
    }
    void Preview(){
        Get<TextBlock>("State").Text="Всё готово к записи";
        Get<TextBlock>("Time").Text="00:18:42";
        for(int i=0;i<16;i++){Wave("A",Math.Pow(Math.Sin(i*.73),2));Wave("B",.76*Math.Pow(Math.Cos(i*1.78),2));}
        Get<TextBox>("Project").Text=@"C:\Проекты";
        foreach(string name in new[]{"Out","Mic"}){
            Get<TextBlock>(name).Text=name=="Out"?"Наушники (USB Audio)":"Микрофон (USB Audio)";
        }
        var view=(FrameworkElement)window.Content;window.Content=null;view.Resources=window.Resources;view.SetValue(Control.FontSizeProperty,14.0);view.SetValue(Control.FontFamilyProperty,window.FontFamily);view.SetValue(Control.ForegroundProperty,window.Foreground);
        foreach(string name in new[]{"Settings","Home","Live","Progress","Paused","Strip","Stalled","Complete","Error"}){
            bool strip=name=="Strip" || name=="Stalled" || name=="Complete" || name=="Error";
            if(strip)DrawStrip(name=="Complete"?100:68,name=="Complete"?"Текст сохранён":name=="Error"?"Ошибка обработки":name=="Stalled"?"Нет обновлений 90 с":"Расшифровка",
                name=="Complete"?"Готово · открыть панель ↗":name=="Error"?"Аудио сохранено · открыть ↗":name=="Stalled"?"Обработка ещё не завершена":"Микрофон  ·  ждут 2",name=="Error" || name=="Stalled");
            string scene=strip?"Strip":name=="Progress"?"Home":name=="Paused"?"Live":name;
            Layout(scene);
            if(name=="Progress"){
                Get<TextBlock>("State").Text="Расшифровка  ·  68 %";
                Get<ProgressBar>("Progress").Visibility=Visibility.Visible;
                Get<ProgressBar>("Progress").Value=68;
            }
            if(name=="Paused"){
                rec=new Recorder();Pause(true);
                Get<TextBlock>("Warning").Text="Пауза · звук не сохраняется";
                Get<TextBlock>("Warning").Visibility=Visibility.Visible;
            }
            foreach(var id in new[]{"Settings","Home","Live","Strip","Header"})
                Get<FrameworkElement>(id).Visibility=(scene==id || (id=="Header" && scene!="Live" && scene!="Strip"))?Visibility.Visible:Visibility.Collapsed;

            view.InvalidateMeasure();view.Measure(new Size(1000,1000));view.Arrange(new Rect(view.DesiredSize));view.UpdateLayout();
            foreach(int scale in new[]{1,2}){
                var img=new RenderTargetBitmap((int)Math.Ceiling(view.DesiredSize.Width*scale),(int)Math.Ceiling(view.DesiredSize.Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                img.Render(view);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
                using(var file=File.Create(name+scale+".png"))png.Save(file);
            }
        }
    }
    [STAThread] public static int Main(string[] args){
        bool preview=args.Contains("--preview");
        try{
            bool first;
            using(var mutex=new System.Threading.Mutex(true,preview?null:@"Local\Slyshno.Panel",out first)){
                if(!first){MessageBox.Show("Слышно уже запущено. Нажмите значок в трее.");return 0;}
                var app=new Application();
                var shell=new Shell{session=args.Contains("--session")};
                shell.Init(preview);
                if(shell.session && shell.project!=null){
                    shell.Safe(delegate{
                        if(args.Contains("--toggle"))shell.Toggle();
                        else if(args.Contains("--settings"))shell.Settings();
                        else shell.Open();
                    });
                }
                if(!preview)app.Run();
                GC.KeepAlive(mutex);
                if(shell.session && !shell.returnToTray)return 20;
            }
            return 0;
        }catch(Exception e){if(preview)File.WriteAllText("preview-error.txt",e.ToString());else MessageBox.Show(e.Message,"Слышно");return 1;}
    }
}




