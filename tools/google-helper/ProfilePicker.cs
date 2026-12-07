using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;

internal static partial class Program
{
    static readonly Color Bg=Color.FromArgb(21,24,24), Card=Color.FromArgb(37,43,41),
        Green=Color.FromArgb(83,252,24), Muted=Color.FromArgb(169,182,174), White=Color.FromArgb(240,245,242);
    static string PickerSetting(string root)=>Path.Combine(root,"wolf-picker-startup.txt");
    static bool ShowPickerAtStartup(string root)
    {
        try {
            var path=PickerSetting(root);
            return !File.Exists(path) || new FileInfo(path).Length>16 ||
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 ||
                File.ReadAllText(path).Trim()!="0";
        } catch { return true; }
    }
    static void AtomicText(string path,string value)
    {
        var temp=path+"."+RandomValue()+".tmp";
        try { File.WriteAllText(temp,value,new UTF8Encoding(false)); File.Move(temp,path,true); }
        finally { File.Delete(temp); }
    }
    static string LocalName(string leaf)=>leaf=="Profile"?"Predvolený profil":leaf=="Profile-PTGamingSK"?"PTGamingSK":leaf["Profile-WOLF-".Length..];
    sealed record PickerProfile(string Leaf,string Name,string GoogleName,string Avatar);
    static List<PickerProfile> GetPickerProfiles(string root)
    {
        var list=new List<PickerProfile>();
        foreach(var dir in Directory.EnumerateDirectories(root).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
        {
            var leaf=Path.GetFileName(dir);
            if(leaf=="Profile" || !ExistingProfile(root,leaf)) continue;
            string name="",avatar="";
            try {
                var file=Path.Combine(dir,"wolf-google-profile.json");
                if(File.Exists(file) && new FileInfo(file).Length<=800000 && (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0)
                {
                    using var data=JsonDocument.Parse(File.ReadAllText(file));
                    var obj=data.RootElement;
                    if(Field(obj,"provider")=="google")
                    {
                        name=new string(Field(obj,"name").Where(c=>!char.IsControl(c)).Take(100).ToArray());
                        avatar=Field(obj,"avatar");
                    }
                }
            } catch {}
            list.Add(new(leaf,LocalName(leaf),name,avatar));
        }
        return ApplySavedOrder(root,list);
    }
    static string OrderFile(string root)=>Path.Combine(root,"wolf-profile-order.json");
    // Order contains only local profile directory identifiers, never identity data.
    static List<PickerProfile> ApplySavedOrder(string root,List<PickerProfile> profiles)
    {
        try {
            var path=OrderFile(root);
            if(!File.Exists(path) || new FileInfo(path).Length>65536 ||
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return profiles;
            var order=JsonSerializer.Deserialize<string[]>(File.ReadAllText(path));
            if(order==null)return profiles;
            var available=profiles.ToDictionary(p=>p.Leaf,StringComparer.Ordinal);
            var result=new List<PickerProfile>();
            foreach(var leaf in order)
                if(leaf!=null && available.Remove(leaf,out var profile))result.Add(profile);
            foreach(var profile in profiles)
                if(available.Remove(profile.Leaf))result.Add(profile);
            return result;
        } catch {return profiles;}
    }
    static void SaveOrder(string root,IEnumerable<string> leaves)
    {
        var order=leaves.ToArray();
        if(order.Length!=order.Distinct(StringComparer.Ordinal).Count() ||
            order.Any(leaf=>leaf=="Profile" || !ExistingProfile(root,leaf)))
            throw new InvalidOperationException("Invalid profile order");
        var json=JsonSerializer.Serialize(order);
        if(Encoding.UTF8.GetByteCount(json)>65536)throw new InvalidOperationException("Profile order too large");
        AtomicText(OrderFile(root),json);
    }
    static Bitmap? ReadAvatar(string data)
    {
        try {
            if(data.Length>700000) return null;
            var comma=data.IndexOf(',');
            if(comma<0 || data[..comma] is not ("data:image/jpeg;base64" or "data:image/png;base64" or "data:image/webp;base64")) return null;
            var bytes=Convert.FromBase64String(data[(comma+1)..]);
            if(bytes.Length>512*1024) return null;
            using var stream=new MemoryStream(bytes,false);
            using var img=Image.FromStream(stream,true,true);
            if(img.Width<1 || img.Height<1 || img.Width>2048 || img.Height>2048) return null;
            var bmp=new Bitmap(96,96,PixelFormat.Format32bppPArgb);
            using var g=Graphics.FromImage(bmp);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            using var clip=new GraphicsPath();
            clip.AddEllipse(0,0,96,96);g.SetClip(clip);
            int side=Math.Min(img.Width,img.Height);
            g.DrawImage(img,new Rectangle(0,0,96,96),new Rectangle((img.Width-side)/2,(img.Height-side)/2,side,side),GraphicsUnit.Pixel);
            return bmp;
        } catch { return null; }
    }
    static Bitmap? BrandImage()
    {
        try {
            var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","wolf-home","wolf-mark.png"));
            using var img=Image.FromFile(path);
            return new Bitmap(img,96,96);
        } catch { return null; }
    }
    static Label Caption(string text,float size,Color color,FontStyle style=FontStyle.Regular)=>new()
    {Text=text,ForeColor=color,Font=new Font("Segoe UI",size,style),TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true,Dock=DockStyle.Fill};
    static Button ActionButton(string text)=>new()
    {Text=text,FlatStyle=FlatStyle.Flat,BackColor=Card,ForeColor=White,Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,AutoSize=true,Padding=new Padding(8,3,8,3)};
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    static void DarkTitleBar(Form form)
    {
        try {
            int enabled=1;
            DwmSetWindowAttribute(form.Handle,20,ref enabled,4);
            int caption=21 | (24<<8) | (24<<16);
            DwmSetWindowAttribute(form.Handle,35,ref caption,4);
            int text=240 | (245<<8) | (242<<16);
            DwmSetWindowAttribute(form.Handle,36,ref text,4);
        } catch {}
    }
    static void RoundCard(Control card)
    {
        if(card.Width<32 || card.Height<32)return;
        using var shape=new GraphicsPath();
        int d=24,w=card.Width,h=card.Height;
        shape.AddArc(0,0,d,d,180,90);shape.AddArc(w-d-1,0,d,d,270,90);
        shape.AddArc(w-d-1,h-d-1,d,d,0,90);shape.AddArc(0,h-d-1,d,d,90,90);
        shape.CloseFigure();
        var previous=card.Region;card.Region=new Region(shape);previous?.Dispose();
    }
    static Bitmap PlusImage()
    {
        var bitmap=new Bitmap(96,96,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(bitmap);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var fill=new SolidBrush(Color.FromArgb(52,66,55));
        using var pen=new Pen(Green,5){StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.FillEllipse(fill,2,2,92,92);g.DrawLine(pen,31,48,65,48);g.DrawLine(pen,48,31,48,65);
        return bitmap;
    }
    static Form BuildPicker(string root,Action<string> select)
    {
        string locale="sk";
        try {
            var marker=Path.Combine(root,"wolf-install-language.txt");
            if(File.Exists(marker) && new FileInfo(marker).Length<=16 && (File.GetAttributes(marker)&FileAttributes.ReparsePoint)==0)
                locale=File.ReadAllText(marker).Trim();
        } catch {}
        string Tr(string sk,string cs,string en)=>locale=="cs"?cs:locale=="en-US"?en:sk;
        var form=new Form{Text=Tr("WOLF Browser – Profily","WOLF Browser – Profily","WOLF Browser – Profiles"),StartPosition=FormStartPosition.CenterScreen,
            ClientSize=new Size(880,560),MinimumSize=new Size(560,440),BackColor=Bg,ForeColor=White,
            Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Dpi,MaximizeBox=false,WindowState=FormWindowState.Normal};
        form.HandleCreated+=(_,_)=>DarkTitleBar(form);
        try { form.Icon=new Icon(Path.Combine(AppContext.BaseDirectory,"..","wolf.ico")); } catch {}
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(26,22,26,18),BackColor=Bg};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
        var logo=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=BrandImage(),Margin=new Padding(0,5,0,5)};
        logo.Disposed+=(_,_)=>logo.Image?.Dispose();
        layout.Controls.Add(logo,0,0);
        layout.Controls.Add(Caption(Tr("Kto používa WOLF Browser?","Kdo používá WOLF Browser?","Who's using WOLF Browser?"),23,Green,FontStyle.Bold),0,1);
        layout.Controls.Add(Caption(Tr("Vyber profil alebo potiahni kartu myšou a zmeň poradie.","Vyber profil nebo přetáhni kartu myší a změň pořadí.","Choose a profile or drag a card to reorder."),11,Muted),0,2);
        // A centered, wrapping grid. Explicit rows center even when a window is resized.
        var cards=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Bg};
        cards.Name="wolf-profile-cards";
        var tiles=new List<Control>();
        var tooltips=new ToolTip();
        form.Disposed+=(_,_)=>tooltips.Dispose();
        Control? draggedTile=null;
        const string dragFormat="PTGamingSK.WOLF.ProfileOrder";
        void ArrangeCards()
        {
            if(tiles.Count==0)return;
            cards.SuspendLayout();
            try {
                var cellWidth=tiles[0].Width+20;
                var cellHeight=tiles[0].Height+18;
                var width=Math.Max(cellWidth,cards.ClientSize.Width-SystemInformation.VerticalScrollBarWidth);
                var columns=Math.Max(1,Math.Min(tiles.Count,width/cellWidth));
                var rows=(tiles.Count+columns-1)/columns;
                var y0=Math.Max(8,(cards.ClientSize.Height-rows*cellHeight)/2);
                for(int i=0;i<tiles.Count;i++){
                    var row=i/columns;
                    var count=Math.Min(columns,tiles.Count-row*columns);
                    var x0=Math.Max(8,(width-count*cellWidth)/2+10);
                    tiles[i].Location=new Point(x0+(i%columns)*cellWidth+cards.AutoScrollPosition.X,y0+row*cellHeight+cards.AutoScrollPosition.Y);
                }
                cards.AutoScrollMinSize=new Size(0,y0+rows*cellHeight+8);
            } finally {cards.ResumeLayout();}
        }
        void MoveCard(Control source,int destination)
        {
            int from=tiles.IndexOf(source);
            int last=tiles.Count-2; // The Add profile card is always last.
            if(from<0 || from>last || destination<0 || destination>last || from==destination)return;
            var updated=tiles.ToList();
            updated.RemoveAt(from);
            updated.Insert(destination,source);
            try {
                SaveOrder(root,updated.Select(c=>c.Tag).OfType<string>());
                tiles.Clear();tiles.AddRange(updated);
                for(int i=0;i<tiles.Count;i++){
                    tiles[i].TabIndex=i;
                    cards.Controls.SetChildIndex(tiles[i],i);
                }
                ArrangeCards();
            } catch {
                MessageBox.Show(form,Tr("Poradie profilov sa nepodarilo uložiť.","Pořadí profilů se nepodařilo uložit.","Could not save profile order."),"WOLF Browser",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        void EnableDrop(Control surface,Control target)
        {
            surface.AllowDrop=true;
            void Over(object? sender,DragEventArgs e)
            {
                e.Effect=draggedTile!=null && draggedTile!=target &&
                    e.Data?.GetDataPresent(dragFormat,false)==true ? DragDropEffects.Move : DragDropEffects.None;
            }
            surface.DragEnter+=Over;surface.DragOver+=Over;
            surface.DragDrop+=(_,e)=>{
                if(draggedTile==null || draggedTile==target || e.Data?.GetDataPresent(dragFormat,false)!=true)return;
                MoveCard(draggedTile,Math.Min(tiles.IndexOf(target),tiles.Count-2));
            };
        }
        cards.SizeChanged+=(_,_)=>ArrangeCards();
        form.Shown+=(_,_)=>ArrangeCards();
        bool chosen=false;
        void Choose(string leaf)
        {
            if(chosen || !ExistingProfile(root,leaf)) return;
            chosen=true;
            try {
                AtomicText(Path.Combine(root,"wolf-last-profile.txt"),leaf);
                select(leaf);
                form.Close();
            } catch { chosen=false; MessageBox.Show(form,Tr("Profil sa nepodarilo otvoriť.","Profil se nepodařilo otevřít.","Could not open profile."),"WOLF Browser",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }
        void AddCard(string title,string subtitle,Bitmap? image,Action click,string accessible,string? leaf=null)
        {
            var tile=new TableLayoutPanel{Width=188,Height=218,ColumnCount=1,RowCount=3,
                Margin=new Padding(8),Padding=new Padding(10),BackColor=Card,Cursor=Cursors.Hand,
                AccessibleName=accessible,AccessibleRole=AccessibleRole.Grouping,Tag=leaf,TabIndex=tiles.Count};
            tile.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
            tile.RowStyles.Add(new RowStyle(SizeType.Absolute,118));
            tile.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var top=Caption(title,11,White,FontStyle.Bold);
            var pic=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=image,Margin=new Padding(15,4,15,4)};
            pic.Disposed+=(_,_)=>pic.Image?.Dispose();
            var open=ActionButton(subtitle);open.Dock=DockStyle.Fill;open.AccessibleName=accessible;
            open.FlatAppearance.BorderColor=Color.FromArgb(62,78,67);
            open.FlatAppearance.MouseOverBackColor=Color.FromArgb(49,70,47);
            open.FlatAppearance.MouseDownBackColor=Color.FromArgb(61,89,55);
            var hoverTimer=new System.Windows.Forms.Timer{Interval=16};
            int hover=0;
            hoverTimer.Tick+=(_,_)=>{
                bool inside=tile.ClientRectangle.Contains(tile.PointToClient(Cursor.Position)) || open.Focused;
                int next=Math.Clamp(hover+(inside?1:-1),0,8);
                if(next==hover){hoverTimer.Stop();return;}
                hover=next;
                tile.BackColor=Color.FromArgb(37+hover*2,43+hover*3,41+hover);
                if(hover==0||hover==8)hoverTimer.Stop();
            };
            foreach(Control c in new Control[]{tile,top,pic,open}){
                c.MouseEnter+=(_,_)=>hoverTimer.Start();c.MouseLeave+=(_,_)=>hoverTimer.Start();
            }
            open.GotFocus+=(_,_)=>hoverTimer.Start();open.LostFocus+=(_,_)=>hoverTimer.Start();
            tile.Disposed+=(_,_)=>hoverTimer.Dispose();
            tile.SizeChanged+=(_,_)=>RoundCard(tile);
            RoundCard(tile);
            open.AutoEllipsis=true;
            open.Click+=(_,_)=>click();
            // The button remains a normal accessible open action. On the picture,
            // title or card background, a click opens and a drag changes order.
            foreach(Control c in new Control[]{tile,top,pic})
            {
                if(leaf==null){c.Click+=(_,_)=>click();continue;}
                Point? down=null;
                tooltips.SetToolTip(c,Tr("Potiahni kartu myšou a zmeň poradie.","Přetáhni kartu myší a změň pořadí.","Drag this card to reorder."));
                c.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left)down=e.Location;};
                c.MouseMove+=(_,e)=>{
                    if(down is not Point origin || e.Button!=MouseButtons.Left)return;
                    var size=SystemInformation.DragSize;
                    var threshold=new Rectangle(origin.X-size.Width/2,origin.Y-size.Height/2,size.Width,size.Height);
                    if(threshold.Contains(e.Location))return;
                    down=null;draggedTile=tile;
                    try{
                        var data=new DataObject();data.SetData(dragFormat,false,leaf);
                        c.DoDragDrop(data,DragDropEffects.Move);
                    } finally {draggedTile=null;}
                };
                c.MouseUp+=(_,e)=>{
                    bool isClick=down.HasValue && e.Button==MouseButtons.Left && c.ClientRectangle.Contains(e.Location);
                    down=null;if(isClick)click();
                };
            }
            foreach(Control c in new Control[]{tile,top,pic,open})EnableDrop(c,tile);
            if(leaf!=null)
            {
                open.KeyDown+=(_,e)=>{
                    if(!e.Alt || (e.KeyCode!=Keys.Left && e.KeyCode!=Keys.Right))return;
                    e.Handled=true;e.SuppressKeyPress=true;
                    MoveCard(tile,tiles.IndexOf(tile)+(e.KeyCode==Keys.Left?-1:1));
                };
            }
            tile.Controls.Add(top,0,0);tile.Controls.Add(pic,0,1);tile.Controls.Add(open,0,2);tiles.Add(tile);cards.Controls.Add(tile);
        }
        foreach(var profile in GetPickerProfiles(root))
        {
            var leaf=profile.Leaf;
            AddCard(profile.Name,string.IsNullOrWhiteSpace(profile.GoogleName)?Tr("Otvoriť profil","Otevřít profil","Open profile"):profile.GoogleName,
                ReadAvatar(profile.Avatar)??BrandImage(),()=>Choose(leaf),Tr("Otvoriť profil ","Otevřít profil ","Open profile ")+profile.Name,leaf);
        }
        AddCard(Tr("Pridať profil","Přidat profil","Add profile"),Tr("+ Pridať","+ Přidat","+ Add"),PlusImage(),()=>{
            using var dialog=new Form{Text=Tr("Nový WOLF profil","Nový WOLF profil","New WOLF profile"),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(350,150),MaximizeBox=false,MinimizeBox=false,BackColor=Bg,ForeColor=White};
            var label=new Label{Text=Tr("Názov profilu","Název profilu","Profile name"),Left=16,Top=15,Width=310,ForeColor=White};
            var input=new TextBox{Left=16,Top=43,Width=316,MaxLength=40};
            var ok=ActionButton(Tr("Vytvoriť","Vytvořit","Create"));ok.SetBounds(210,94,122,36);ok.DialogResult=DialogResult.OK;
            dialog.Controls.AddRange(new Control[]{label,input,ok});dialog.AcceptButton=ok;
            if(dialog.ShowDialog(form)!=DialogResult.OK)return;
            var leaf="Profile-WOLF-"+input.Text.Trim();
            if(!ValidLeaf(leaf)||Directory.Exists(Path.Combine(root,leaf))||File.Exists(Path.Combine(root,leaf)))
            {MessageBox.Show(form,Tr("Neplatný názov alebo profil už existuje.","Neplatný název nebo profil již existuje.","Invalid name or profile already exists."),"WOLF Browser");return;}
            try {Directory.CreateDirectory(Path.Combine(root,leaf));Choose(leaf);}
            catch {MessageBox.Show(form,Tr("Profil sa nepodarilo vytvoriť.","Profil se nepodařilo vytvořit.","Could not create profile."),"WOLF Browser");}
        },Tr("Pridať nový profil","Přidat nový profil","Add new profile"));
        layout.Controls.Add(cards,0,3);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(8,12,8,0)};
        var check=new CheckBox{Text=Tr("Zobraziť pri spustení","Zobrazit při spuštění","Show at startup"),AutoSize=true,Checked=ShowPickerAtStartup(root),ForeColor=White,Name="wolf-picker-startup",Padding=new Padding(5)};
        check.CheckedChanged+=(_,_)=>{
            try {AtomicText(PickerSetting(root),check.Checked?"1":"0");}
            catch {MessageBox.Show(form,Tr("Nastavenie sa nepodarilo uložiť.","Nastavení se nepodařilo uložit.","Could not save setting."),"WOLF Browser");}
        };
        footer.Controls.Add(check);
        layout.Controls.Add(footer,0,4);form.Controls.Add(layout);
        return form;
    }
    static int RunPicker(string root)
    {
        Directory.CreateDirectory(root);
        if(!Directory.Exists(Path.Combine(root,"Profile")))Directory.CreateDirectory(Path.Combine(root,"Profile"));
        using var mutex=new Mutex(true,@"Local\WOLF-ProfilePicker-"+B64(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(root))),out var first);
        if(!first)return 0;
        int result=0;
        var thread=new Thread(()=>{
            try {
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                using var form=BuildPicker(root,leaf=>{if(LaunchBrowser(root,leaf)!=0)throw new InvalidOperationException();});
                Application.Run(form);
            } catch {result=4;}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        return result;
    }
    static bool PickerSelfTest()
    {
        var root=Path.Combine(Path.GetTempPath(),"wolf-picker-test-"+RandomValue());
        try {
            Directory.CreateDirectory(Path.Combine(root,"Profile"));
            Directory.CreateDirectory(Path.Combine(root,"Profile-WOLF-Example"));
            Directory.CreateDirectory(Path.Combine(root,"unrelated"));
            File.WriteAllText(Path.Combine(root,"Profile-WOLF-Example","wolf-google-profile.json"),"{\"provider\":\"google\",\"name\":\"Example account\",\"avatar\":\"\"}");
            var profiles=GetPickerProfiles(root);
            if(profiles.Count!=1||profiles.Any(p=>p.Leaf=="Profile")||!profiles.Any(p=>p.GoogleName=="Example account")||!ShowPickerAtStartup(root))return false;
            Directory.CreateDirectory(Path.Combine(root,"Profile-PTGamingSK"));
            Directory.CreateDirectory(Path.Combine(root,"Profile-WOLF-New"));
            SaveOrder(root,new[]{"Profile-WOLF-Example","Profile-PTGamingSK"});
            if(!GetPickerProfiles(root).Select(p=>p.Leaf).SequenceEqual(new[]{"Profile-WOLF-Example","Profile-PTGamingSK","Profile-WOLF-New"}))return false;
            AtomicText(OrderFile(root),JsonSerializer.Serialize(new[]{"Profile-WOLF-New","Profile-WOLF-New","Profile","../outside","Profile-WOLF-Missing","Profile-PTGamingSK"}));
            if(!GetPickerProfiles(root).Select(p=>p.Leaf).SequenceEqual(new[]{"Profile-WOLF-New","Profile-PTGamingSK","Profile-WOLF-Example"}))return false;
            AtomicText(OrderFile(root),"invalid JSON");
            if(GetPickerProfiles(root).Count!=3)return false;
            AtomicText(PickerSetting(root),"0");
            if(ShowPickerAtStartup(root))return false;
            AtomicText(PickerSetting(root),"1");
            if(!ShowPickerAtStartup(root))return false;
            return ReadAvatar("data:image/svg+xml;base64,AAAA")==null;
        } finally {Directory.Delete(root,true);}
    }
}
