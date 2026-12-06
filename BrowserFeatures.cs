using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace WolfBrowser;

internal sealed partial class Browser
{
    TextBlock Detail(string text,double size=14)=>new(){Text=text,Foreground=White,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};
    Button ActionButton(string text,Action action,double width=260)
    {
        var b=Btn(text,text,action,width);b.FontSize=14;b.HorizontalAlignment=HorizontalAlignment.Left;return b;
    }
    void ShowPasswordSettings()
    {
        var d=Dialog("Heslá a automatické vypĺňanie",640,440);
        var s=new StackPanel{Margin=new Thickness(24)};d.Content=new ScrollViewer{Content=s,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var heading=Detail("Heslá a prihlásenia",24);heading.Foreground=Green;s.Children.Add(heading);
        var pw=new CheckBox{Content="Ponúkať uloženie hesiel",IsChecked=preferences.SavePasswords,Foreground=White,Margin=new Thickness(0,0,0,12)};
        var fill=new CheckBox{Content="Automaticky vypĺňať bežné údaje formulárov",IsChecked=preferences.Autofill,Foreground=White,Margin=new Thickness(0,0,0,16)};
        void Apply(){preferences=preferences with{SavePasswords=pw.IsChecked==true,Autofill=fill.IsChecked==true};if(Core is{} c){c.Profile.IsPasswordAutosaveEnabled=preferences.SavePasswords;c.Profile.IsGeneralAutofillEnabled=preferences.Autofill;}Save("settings.json",preferences);}
        pw.Click+=(_,_)=>Apply();fill.Click+=(_,_)=>Apply();s.Children.Add(pw);s.Children.Add(fill);
        s.Children.Add(Detail("WebView2 ukladá nové heslá a údaje profilu do vlastného lokálneho úložiska. Po prihlásení môžu stránky zachovať reláciu podľa svojich pravidiel. Niektoré služby môžu prihlásenie v zabudovanom prehliadači odmietnuť."));
        s.Children.Add(Detail("Priamy import existujúcich hesiel z Chrome do správcu WebView2 nie je podporovaný. Použi dôveryhodného správcu hesiel s oficiálnym importom z Chrome alebo sa prihlás znova a ulož heslá. Súbor CSV s heslami nikomu neposielaj.",13));
        s.Children.Add(ActionButton("Prenos hesiel z Chrome",()=>{d.Close();ShowPasswordTransfer();}));s.Children.Add(ActionButton("Zatvoriť",()=>d.Close(),130));d.ShowDialog();
    }
    async Task ShowExtensions()
    {
        var profile=Core?.Profile;
        if(profile==null){MessageBox.Show(this,"Najskôr otvor funkčnú kartu.","Rozšírenia");return;}
        var d=Dialog("Rozšírenia | WOLF Browser",730,490);
        var root=new DockPanel{Margin=new Thickness(22)};d.Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var heading=Detail("Rozšírenia",24);heading.Foreground=Green;top.Children.Add(heading);
        top.Children.Add(Detail("Pridaj dôveryhodné kompatibilné rozšírenie z lokálneho rozbaleného priečinka s manifest.json. Rozšírenia môžu čítať údaje stránok. Nainštaluj iba tie, ktorým dôveruješ. Chrome Web Store a rozšírenia vyžadujúce lištu či iné nepodporované API nemusia fungovať.",13));
        var controls=new WrapPanel{Margin=new Thickness(0,4,0,10)};top.Children.Add(controls);
        var message=Detail("",12);message.Foreground=Muted;top.Children.Add(message);
        var list=new ListBox{Background=Surface,Foreground=White,BorderThickness=new Thickness(0)};root.Children.Add(list);
        bool busy=false;
        async Task Refresh(){list.Items.Clear();foreach(var ext in await profile.GetBrowserExtensionsAsync())list.Items.Add(new ListBoxItem{Content=ext.Name+"   •   "+(ext.IsEnabled?"Zapnuté":"Vypnuté"),Tag=ext,Foreground=White,Padding=new Thickness(8)});}
        CoreWebView2BrowserExtension? Selected()=> (list.SelectedItem as ListBoxItem)?.Tag as CoreWebView2BrowserExtension;
        async Task Run(Func<Task> action){if(busy)return;busy=true;controls.IsEnabled=false;try{await action();if(d.IsVisible){await Refresh();message.Text="Hotovo. Ak treba, obnov stránku.";}}catch(Exception ex){if(d.IsVisible)message.Text="Operácia zlyhala: "+ex.Message;}finally{busy=false;controls.IsEnabled=true;}}
        controls.Children.Add(ActionButton("Pridať z priečinka",()=>_=Run(async ()=>{
            var picker=new OpenFolderDialog{Title="Vyber priečinok dôveryhodného rozšírenia"};
            if(picker.ShowDialog(d)!=true)return;
            string path=picker.FolderName;
            if(!File.Exists(Path.Combine(path,"manifest.json")))throw new InvalidOperationException("V priečinku chýba manifest.json.");
            if(MessageBox.Show(d,"Povoliť toto rozšírenie? Môže získať prístup k údajom webov podľa svojich oprávnení.\n\n"+path,"Rozšírenia",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            await profile.AddBrowserExtensionAsync(path);
        }),180));
        controls.Children.Add(ActionButton("Zapnúť / vypnúť",()=>{if(Selected() is{} x)_=Run(()=>x.EnableAsync(!x.IsEnabled));},150));
        controls.Children.Add(ActionButton("Odstrániť",()=>{if(Selected() is{} x&&MessageBox.Show(d,"Odstrániť "+x.Name+"?","Rozšírenia",MessageBoxButton.YesNo)==MessageBoxResult.Yes)_=Run(()=>x.RemoveAsync());},115));
        d.Loaded+=async (_,_)=>{try{await Refresh();}catch(Exception ex){message.Text="Rozšírenia nie sú dostupné: "+ex.Message;}};
        d.ShowDialog();await Task.CompletedTask;
    }
    void RegisterDefaultBrowser()
    {
        string? exe=Environment.ProcessPath;
        if(string.IsNullOrEmpty(exe)||!File.Exists(exe)){MessageBox.Show(this,"Nenašiel sa spustiteľný súbor.","Predvolený prehliadač");return;}
        if(MessageBox.Show(this,"Zaregistrovať WOLF Browser vo Windows pre HTTP a HTTPS? Potom si ho vyberieš v systémových nastaveniach. Priečinok aplikácie potom nepresúvaj.","Predvolený prehliadač",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        try
        {
            const string prog="PTGamingSK.WolfBrowser.URL";
            const string cap=@"Software\PTGamingSK\WOLF Browser\Capabilities";
            using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Classes\"+prog)){key.SetValue("","WOLF Browser URL");key.SetValue("URL Protocol","");using var icon=key.CreateSubKey("DefaultIcon");icon.SetValue("","\""+exe+"\",0");using var command=key.CreateSubKey(@"shell\open\command");command.SetValue("","\""+exe+"\" \"%1\"");}
            using(var key=Registry.CurrentUser.CreateSubKey(cap)){key.SetValue("ApplicationName","WOLF Browser");key.SetValue("ApplicationDescription","PTGamingSK WOLF EDITION");using var urls=key.CreateSubKey("URLAssociations");urls.SetValue("http",prog);urls.SetValue("https",prog);}
            using(var key=Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))key.SetValue("WOLF Browser",cap);
            Process.Start(new ProcessStartInfo("ms-settings:defaultapps"){UseShellExecute=true});
        }
        catch(Exception ex){MessageBox.Show(this,"Registrácia zlyhala: "+ex.Message,"WOLF Browser");}
    }
}
