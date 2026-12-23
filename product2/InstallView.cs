using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class InstallView {
    static Stream Asset(string id){return Assembly.GetExecutingAssembly().GetManifestResourceStream(id);}
    static BitmapImage ImageFrom(string id){
        using(var s=Asset(id)){
            var img=new BitmapImage();
            img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=s;img.EndInit();
            return img;
        }
    }
    public static bool Show(string target,bool preview,out bool auto,Version old=null){
        var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Slyshno-"+Guid.NewGuid().ToString("N")));
        try {
            foreach(var font in new[]{"Regular","Bold"}){
                using(var src=Asset(font))
                using(var dest=File.Create(Path.Combine(temp.FullName,font+".ttf")))src.CopyTo(dest);
            }
            Window w;
            using(var s=Asset("UI"))w=(Window)XamlReader.Load(s);
            var fonts=new Uri(temp.FullName+"\\").AbsoluteUri;
            w.Resources["Display"]=new FontFamily(fonts+"#Prism Display, Segoe UI");
            w.FontFamily=new FontFamily(fonts+"#Prism Text, Segoe UI");
            w.Resources["Body"]=w.FontFamily;
            bool upgrade=old!=null;
            bool repair=upgrade && old.Equals(new Version("2.3.2"));
            w.Title=upgrade?"Обновление · Слышно":"Установка · Слышно";
            w.Topmost=false;w.ShowInTaskbar=true;w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
            ((Image)w.FindName("Mark")).Source=ImageFrom("Mark");
            ((Image)w.FindName("Ribbon")).Source=ImageFrom("Glass");
            ((Button)w.FindName("Setup")).Visibility=Visibility.Collapsed;
            ((Button)w.FindName("Close")).Click+=delegate{w.Close();};
            w.MouseLeftButtonDown+=delegate{w.DragMove();};
            var home=(StackPanel)w.FindName("Home");
            home.Children.RemoveRange(1,home.Children.Count-1);
            var group=new StackPanel{Margin=new Thickness(22,0,22,22)};
            home.Children.Add(group);
            group.Children.Add(new TextBlock{Text=upgrade?(repair?"Восстановить Слышно 2.3.2":"Обновить Слышно   "+old+"  →  2.3.2"):"Установка для этого пользователя",FontFamily=(FontFamily)w.Resources["Display"],FontSize=17});
            group.Children.Add(new TextBlock{Text=upgrade?"Встречи, очередь, настройки и автозапуск сохранятся. Программа перезапустится после проверки файлов.":"Модель GigaAM v3 уже в комплекте. Звук и текст обрабатываются на этом компьютере.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,12),Foreground=Brushes.DarkSlateGray});
            group.Children.Add(new TextBlock{Text=target,ToolTip=target,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12,Foreground=Brushes.SlateGray});
            var check=new CheckBox{Content="Запускать при входе в Windows",IsChecked=true,Margin=new Thickness(0,17,0,18),VerticalContentAlignment=VerticalAlignment.Center};
            if(!upgrade)group.Children.Add(check);else group.Children.Add(new Border{Height=20});
            var install=new Button{Content=upgrade?(repair?"Восстановить":"Обновить и открыть"):"Установить Слышно",FontSize=16,Height=50,Background=(Brush)w.Resources["ink"],Foreground=Brushes.White,IsDefault=true};
            install.Click+=delegate{w.DialogResult=true;};
            group.Children.Add(install);
            auto=false;
            if(preview){
                var view=(FrameworkElement)w.Content;w.Content=null;view.Resources=w.Resources;
                view.SetValue(Control.FontSizeProperty,14.0);view.SetValue(Control.FontFamilyProperty,w.FontFamily);view.SetValue(Control.ForegroundProperty,w.Foreground);
                view.Measure(new Size(1000,1000));view.Arrange(new Rect(view.DesiredSize));view.UpdateLayout();
                var img=new RenderTargetBitmap((int)Math.Ceiling(view.DesiredSize.Width*2),(int)Math.Ceiling(view.DesiredSize.Height*2),192,192,PixelFormats.Pbgra32);
                img.Render(view);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
                using(var file=File.Create(upgrade?"Upgrade2.png":"Install2.png"))png.Save(file);
                return false;
            }
            bool ok=w.ShowDialog()==true;
            auto=check.IsChecked==true;
            return ok;
        } finally {
            try{
                File.Delete(Path.Combine(temp.FullName,"Regular.ttf"));
                File.Delete(Path.Combine(temp.FullName,"Bold.ttf"));
                temp.Delete();
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
