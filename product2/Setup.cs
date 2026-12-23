using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyVersion("2.3.2.0")]
partial class Setup {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Slyshno";
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Slyshno");
    static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Слышно.lnk");
    static string App {get{return Path.Combine(root,"Слышно.exe");}}
    static string Uninstaller {get{return Path.Combine(root,"Remove.exe");}}
    static string Quote(string s){return "\""+s+"\"";}
    static void Register(bool auto){
        using(var key=Registry.CurrentUser.CreateSubKey(Key)){
            key.SetValue("DisplayName","Слышно");
            key.SetValue("DisplayVersion",Current);
            key.SetValue("DisplayIcon",App);
            key.SetValue("InstallLocation",root);
            key.SetValue("UninstallString",Quote(Uninstaller));
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut=shell.CreateShortcut(link);
        shortcut.TargetPath=App;shortcut.WorkingDirectory=root;shortcut.Save();
        if(auto)using(var key=Registry.CurrentUser.CreateSubKey(Run))key.SetValue("Slyshno",Quote(App));
    }
    static void Remove(bool test){
        if(!File.Exists(Path.Combine(root,"installed")))throw new IOException("Папка установки не найдена.");
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("List"))
        using(var reader=new StreamReader(stream)){
            string relative;
            while((relative=reader.ReadLine())!=null){
                string file=Path.Combine(root,relative);
                if(File.Exists(file))File.Delete(file);
                string parent=Path.GetDirectoryName(file);
                while(parent!=root && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any()){
                    Directory.Delete(parent);parent=Path.GetDirectoryName(parent);
                }
            }
        }
        File.Delete(Uninstaller);
        if(!test){
            using(var key=Registry.CurrentUser.CreateSubKey(Run)){
                if((string)key.GetValue("Slyshno")==Quote(App))key.DeleteValue("Slyshno",false);
            }
            File.Delete(link);
            Registry.CurrentUser.DeleteSubKeyTree(Key,false);
        }
        File.Delete(Path.Combine(root,"installed"));
        if(!Directory.EnumerateFileSystemEntries(root).Any())Directory.Delete(root);
    }
    [STAThread] static int Main(string[] args){
        bool test=args.Length==1 && args[0]=="--selftest";
        try{
            if(test){
                root=Path.Combine(Environment.CurrentDirectory,"Isolated-"+Guid.NewGuid().ToString("N"));
#if !REMOVE
                bool ignored;
                InstallView.Show(@"C:\Users\User\AppData\Local\Programs\Slyshno",true,out ignored);
                InstallView.Show("Slyshno",true,out ignored,new Version("2.1.0"));
#endif
                CheckFreshInstall();
                Extract(true);
                File.WriteAllText(Path.Combine(root,"keep.md"),"keep");
                CheckUpgrade();
                var start=new ProcessStartInfo(App,"--preview"){WorkingDirectory=Environment.CurrentDirectory,UseShellExecute=false};
                using(var p=Process.Start(start)){p.WaitForExit();if(p.ExitCode!=0)throw new IOException("preview");}
                var check=new ProcessStartInfo(Path.Combine(root,"Engine.exe"),Quote(Path.Combine(Environment.CurrentDirectory,"sample"))){UseShellExecute=false,CreateNoWindow=true};
                using(var p=Process.Start(check)){p.WaitForExit();if(p.ExitCode!=0)throw new IOException("ASR "+p.ExitCode);}
                Remove(true);
                if(Directory.GetFileSystemEntries(root).Length!=1 || !File.Exists(Path.Combine(root,"keep.md")))throw new IOException("remove");
                File.WriteAllText("install-test.txt","PASS locked-stage collision cleanup fresh upgrade rollback downgrade preserve preview ASR remove "+root);
                return 0;
            }
#if REMOVE
            Mutex app;
            if(Mutex.TryOpenExisting(@"Local\Slyshno.Meetings",out app)){
                app.Dispose();throw new IOException("Сначала выйдите из приложения через меню в трее.");
            }
            if(args.Length==1 && args[0]=="--finish"){
                Thread.Sleep(1000);
                Remove(false);
                MessageBox.Show("Программа удалена. Тексты, настройки и незавершённые записи сохранены.","Слышно");
            }else if(MessageBox.Show("Удалить Слышно? Ваши встречи останутся на компьютере.","Слышно",MessageBoxButtons.YesNo)==DialogResult.Yes){
                string copy=Path.Combine(Path.GetTempPath(),"Slyshno-"+Guid.NewGuid().ToString("N")+".exe");
                File.Copy(Application.ExecutablePath,copy);
                Process.Start(new ProcessStartInfo(copy,"--finish"){WorkingDirectory=Path.GetTempPath(),UseShellExecute=false});
            }
#else
            bool first;
            using(var guard=new Mutex(true,@"Local\Slyshno.Upgrade",out first)){
                if(!first)throw new IOException("Другой установщик уже запущен.");
                Version old=Previous();
                if(old==null && File.Exists(link))throw new IOException("В меню «Пуск» уже есть ярлык «Слышно».");
                bool auto;
                if(!InstallView.Show(root,false,out auto,old))return 0;
                if(!CanUpdate())return 0;
                using(var lockApp=new Mutex(false,@"Local\Slyshno.Meetings",out first)){
                    if(!first || Running("Panel"))throw new IOException("Закройте «Слышно» и повторите обновление.");
                    Extract();
                    if(old==null)Register(auto);
                }
            }
            Process.Start(App);
#endif
            return 0;
        }catch(Exception e){
            if(test)File.WriteAllText("install-test.txt",e.ToString());else MessageBox.Show(e.Message,"Слышно");
            return 1;
        }
    }
}

