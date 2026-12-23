using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class Setup {
    const string Current="2.3.2";
    static string Marker {get{return Path.Combine(root,"installed");}}
    static Version Previous(){
        if(!Directory.Exists(root))return null;
        Version v;
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0 || !File.Exists(App) ||
           !File.Exists(Uninstaller) || !File.Exists(Marker) || !Version.TryParse(File.ReadAllText(Marker).Trim(),out v))
            throw new IOException("В папке нет подтверждённой установки «Слышно». Файлы оставлены без изменений.");
        if(v>new Version(Current))throw new IOException("Уже установлена более новая версия "+v+".");
        return v;
    }
    static string Digest(string path){
        using(var input=File.OpenRead(path))using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    }
    static void ClearScratch(string folder){
        try{
            if(!Directory.Exists(folder))return;
            foreach(string file in Directory.GetFiles(folder))File.Delete(file);
            Directory.Delete(folder);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectory(string path,IntPtr security);

    static bool Blocked(IOException e){
        int code=e.HResult & 0xffff;
        return code==5 || code==32 || code==33;
    }
    static void PublishFresh(string stage,List<string> paths,Dictionary<string,string> expected){
        // Prefer atomic publication. A scanner can hold files without FILE_SHARE_DELETE.
        for(int attempt=0;attempt<4;attempt++){
            try{Directory.Move(stage,root);return;}
            catch(UnauthorizedAccessException){}
            catch(IOException e){if(!Blocked(e))throw;}
            if(attempt<3)Thread.Sleep(100<<attempt);
        }
        // Never merge into a directory another process created during extraction.
        if(!CreateDirectory(root,IntPtr.Zero)){
            int error=Marshal.GetLastWin32Error();
            if(error==5)throw new UnauthorizedAccessException(root);
            throw new IOException("Не удалось создать папку программы. "+new System.ComponentModel.Win32Exception(error).Message);
        }
        var written=new List<string>();
        try{
            foreach(string name in paths.Concat(new[]{"installed"})){
                string source=Path.Combine(stage,name),target=Path.Combine(root,name);
                using(var input=File.OpenRead(source))
                using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    written.Add(target);
                    input.CopyTo(output);
                }
                if(Digest(target)!=expected[name])throw new InvalidDataException("Ошибка копирования файла "+name);
            }
        }catch{
            foreach(string path in written){
                try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            try{Directory.Delete(root);}catch(IOException){}catch(UnauthorizedAccessException){}
            throw;
        }
    }
    static void CheckFreshInstall(){
        string stage=root+".stage-test";
        Directory.CreateDirectory(stage);
        string file=Path.Combine(stage,"sample");
        File.WriteAllText(file,"verified");
        File.WriteAllText(Path.Combine(stage,"installed"),Current);
        var expected=new Dictionary<string,string>{{"sample",Digest(file)},{"installed",Digest(Path.Combine(stage,"installed"))}};
        using(var held=File.OpenRead(file)){
            try{PublishFresh(stage,new List<string>{"sample","missing"},expected);throw new Exception("missing file accepted");}
            catch(FileNotFoundException){}
            if(Directory.Exists(root))throw new Exception("partial install");
            PublishFresh(stage,new List<string>{"sample"},expected);
            if(!Directory.Exists(stage) || File.ReadAllText(Path.Combine(root,"sample"))!="verified" ||
               File.ReadAllText(Marker)!=Current)throw new Exception("locked stage");
            try{PublishFresh(stage,new List<string>{"sample"},expected);throw new Exception("collision");}
            catch(IOException){}
            if(File.ReadAllText(Path.Combine(root,"sample"))!="verified")throw new Exception("overwritten");
        }
        ClearScratch(stage);
        ClearScratch(root);
        ExtractFiles(true,-1,true);
        if(Previous().ToString()!=Current)throw new Exception("locked payload");
        Remove(true);
        if(Directory.Exists(root))throw new Exception("locked payload cleanup");
    }
    static void Extract(bool test=false,int failAfter=-1){
        try{ExtractFiles(test,failAfter);}
        catch(UnauthorizedAccessException e){throw AccessError(e);}
        catch(IOException e){if(!Blocked(e))throw;throw AccessError(e);}
    }
    static IOException AccessError(Exception e){
        return new IOException("Windows не разрешила запись или замену файлов в "+Path.GetDirectoryName(root)+
            ". Закройте «Слышно» и повторите установку. Если ошибка повторится, передайте этот код и путь в ИТ-службу."+
            Environment.NewLine+"Код "+(e.HResult & 0xffff)+". "+e.Message,e);
    }
    static void ExtractFiles(bool test,int failAfter,bool lockStage=false){
        Version previous=Previous();
        string stage=root+".stage-"+Guid.NewGuid().ToString("N"),backup=stage+".old";
        bool retain=false;
        var changed=new List<string>();
        var paths=new List<string>();
        var expected=new Dictionary<string,string>();
        Directory.CreateDirectory(stage);
        try{
            var assembly=Assembly.GetExecutingAssembly();
            using(var stream=assembly.GetManifestResourceStream("Payload"))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
            using(var hashes=new StreamReader(assembly.GetManifestResourceStream("Digests"))){
                foreach(var entry in zip.Entries){
                    string name=entry.FullName;
                    if(Path.GetFileName(name)!=name || name.Contains(":") || name=="installed")throw new InvalidDataException();
                    string path=Path.Combine(stage,name);
                    entry.ExtractToFile(path);
                    expected.Add(name,Digest(path));
                    if(hashes.ReadLine()!=expected[name]+" "+name)throw new InvalidDataException("Проверка файла не прошла: "+name);
                    paths.Add(name);
                }
                if(hashes.ReadLine()!=null || !paths.Contains("Panel.exe") || !paths.Contains("Слышно.exe") ||
                   !paths.Contains("Remove.exe"))throw new InvalidDataException();
            }
            File.WriteAllText(Path.Combine(stage,"installed"),Current);
            if(previous==null){
                expected.Add("installed",Digest(Path.Combine(stage,"installed")));
                // Exercise the full payload with a reader blocking the directory rename.
                using(var reader=test && lockStage ? File.OpenRead(Path.Combine(stage,"Panel.exe")) : null){
                    PublishFresh(stage,paths,expected);
                }
                return;
            }
            if(!previous.Equals(Previous()))throw new IOException("Установка изменилась. Запустите обновление ещё раз.");
            Directory.CreateDirectory(backup);
            paths.Add("installed"); // Commit the version only after every binary.
            try{
                foreach(string name in paths){
                    string target=Path.Combine(root,name),source=Path.Combine(stage,name);
                    if(File.Exists(target)){
                        if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Недопустимая ссылка в папке приложения.");
                        if(Digest(target)==Digest(source))continue;
                        File.Replace(source,target,Path.Combine(backup,name));
                    }else File.Move(source,target);
                    changed.Add(name);
                    if(test && changed.Count==failAfter)throw new IOException("test rollback");
                }
                if(!test)using(var key=Registry.CurrentUser.CreateSubKey(Key))key.SetValue("DisplayVersion",Current);
            }catch{
                retain=true;
                for(int i=changed.Count-1;i>=0;i--){
                    string name=changed[i],saved=Path.Combine(backup,name),target=Path.Combine(root,name);
                    if(File.Exists(saved))File.Replace(saved,target,null);
                    else File.Delete(target);
                }
                retain=false;
                throw;
            }
        }finally{
            ClearScratch(stage);
            if(!retain)ClearScratch(backup);
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint msg,IntPtr wp,IntPtr lp);
    static bool Running(string name){
        Mutex m;
        if(!Mutex.TryOpenExisting(@"Local\Slyshno."+name,out m))return false;
        m.Dispose();return true;
    }
    static bool CanUpdate(){
        while(Running("Meetings") || Running("Panel")){
            // Close only our idle tray. Never terminate the capture or speech process.
            IntPtr hwnd=FindWindow("SlyshnoTray","Слышно");
            int id;
            if(!Running("Panel") && hwnd!=IntPtr.Zero && GetWindowThreadProcessId(hwnd,out id)!=0){
                try{
                    using(var tray=Process.GetProcessById(id)){
                        if(string.Equals(tray.MainModule.FileName,App,StringComparison.OrdinalIgnoreCase) && !Running("Panel")){
                            PostMessage(hwnd,0x10,IntPtr.Zero,IntPtr.Zero);
                            tray.WaitForExit(3000);
                            if(!Running("Meetings") && !Running("Panel"))break;
                        }
                    }
                }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
            if(MessageBox.Show("Дождитесь окончания записи и расшифровки. Выберите «Выход» в трее и нажмите «Повторить».",
                "Обновление Слышно",MessageBoxButtons.RetryCancel)!=DialogResult.Retry)return false;
        }
        return true;
    }
    static void CheckUpgrade(){
        File.WriteAllText(Marker,"2.1.0");
        string panel=Path.Combine(root,"Panel.exe"),tray=App;
        File.WriteAllText(panel,"old panel");File.WriteAllText(tray,"old tray");
        try{Extract(true,2);throw new Exception("rollback not exercised");}
        catch(IOException e){if(e.Message!="test rollback")throw;}
        if(File.ReadAllText(panel)!="old panel" || File.ReadAllText(tray)!="old tray" ||
           File.ReadAllText(Marker)!="2.1.0")throw new Exception("rollback");
        File.WriteAllText(Marker,"99.0.0");
        try{Previous();throw new Exception("downgrade");}catch(IOException){}
        File.WriteAllText(Marker,"2.1.0");
        Extract(true);
        if(Previous().ToString()!=Current || File.ReadAllText(Path.Combine(root,"keep.md"))!="keep")throw new Exception("upgrade");
    }
}
