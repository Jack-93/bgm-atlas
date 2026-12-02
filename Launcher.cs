using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;

internal class Sheet {
    public string Name;
    public SortedDictionary<int, Dictionary<string,string>> Rows = new SortedDictionary<int, Dictionary<string,string>>();
    public static string Val(Dictionary<string,string> row,string col){string value;return row.TryGetValue(col,out value)?value:"";}
    public static IEnumerable<Sheet> Read(string file){
        using(var zip=ZipFile.OpenRead(file)){
            Func<string,XDocument> xml=path=>{var part=zip.GetEntry(path);if(part==null)throw new InvalidDataException("시트 파일을 찾을 수 없습니다.");if(part.Length>100000000)throw new InvalidDataException("시트가 너무 큽니다.");using(var stream=part.Open())return XDocument.Load(stream);};
            Func<XElement,string> rich=e=>String.Concat(e.Descendants().Where(x=>x.Name.LocalName=="t"&&x.Parent.Name.LocalName!="rPh").Select(x=>x.Value));
            var strings=zip.GetEntry("xl/sharedStrings.xml")==null?new string[0]:xml("xl/sharedStrings.xml").Descendants().Where(x=>x.Name.LocalName=="si").Select(rich).ToArray();
            var rel=xml("xl/_rels/workbook.xml.rels").Root.Elements().ToDictionary(x=>(string)x.Attribute("Id"),x=>(string)x.Attribute("Target"));
            foreach(var entry in xml("xl/workbook.xml").Descendants().Where(x=>x.Name.LocalName=="sheet")){
                string target=rel[entry.Attributes().First(a=>a.Name.LocalName=="id").Value];
                string path=Uri.UnescapeDataString(new Uri(new Uri("https://local/xl/workbook.xml"),target).AbsolutePath.TrimStart('/'));
                if(!path.StartsWith("xl/worksheets/"))continue;
                var sheet=new Sheet{Name=(string)entry.Attribute("name")};var doc=xml(path);
                foreach(var row in doc.Descendants().Where(x=>x.Name.LocalName=="row")){
                    var data=new Dictionary<string,string>();
                    foreach(var c in row.Elements().Where(x=>x.Name.LocalName=="c")){
                        string col=Regex.Match((string)c.Attribute("r")??"","^[A-Z]+").Value;
                        var v=c.Elements().FirstOrDefault(x=>x.Name.LocalName=="v");string value=v==null?"":v.Value;
                        string t=(string)c.Attribute("t");if(t=="e")continue;if(t=="inlineStr")value=rich(c);else if(t=="s")value=strings[int.Parse(value)];
                        if(col!=""&&!String.IsNullOrWhiteSpace(value))data[col]=value;
                    }
                    if(data.Count>0)sheet.Rows[(int)row.Attribute("r")]=data;
                }
                foreach(var merge in doc.Descendants().Where(x=>x.Name.LocalName=="mergeCell")){
                    var m=Regex.Match((string)merge.Attribute("ref")??"",@"^([A-Z]+)(\d+):\1(\d+)$");if(!m.Success)continue;
                    int from=int.Parse(m.Groups[2].Value),to=int.Parse(m.Groups[3].Value);string col=m.Groups[1].Value;
                    if(!sheet.Rows.ContainsKey(from))continue;string val=Val(sheet.Rows[from],col);if(val=="")continue;
                    foreach(var row in sheet.Rows.Where(r=>r.Key>from&&r.Key<=to&&!r.Value.ContainsKey(col)))row.Value[col]=val;
                }
                if(sheet.Rows.Count>0&&sheet.Rows.Values.SelectMany(r=>r.Keys).Distinct().Count()>1)yield return sheet;
            }
        }
    }
}

internal class Atlas : Window {
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DokkaebiSound","BGMAtlas");
    static readonly string db=Path.Combine(folder,"atlas-data.xml");
    const string Guide="1. 엑셀 불러오기\r\n최신 엑셀 파일을 열고 사용하세요, excel이 최신화되면 다시 엑셀 불러오기하고 사용하세요\r\n\r\n2. 문자열로 찾고, 복사까지\r\nBGM별로, 맵별로 검색할 수 있습니다. 클릭 시 문자열 복사도 됩니다\r\n\r\n3. 끝.";
    static XElement Pair(string a,string b){return new XElement("pair",new XAttribute("bgm",a),new XAttribute("map",b));}
    static string Attr(XElement e,string a){return e==null?"":(string)e.Attribute(a)??"";}
    static XDocument Demo(){return new XDocument(new XElement("atlas",Pair("Forest_Day","시작의 숲"),Pair("Forest_Day","이끼 오솔길"),Pair("Forest_Night","시작의 숲"),Pair("Town_Theme","마을 광장")));}
    static string Norm(string s){return Regex.Replace(s.Normalize(NormalizationForm.FormKC),@"[\s_-]+","").ToLowerInvariant();}

    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static readonly Brush ink=Paint("#23362D"),green=Paint("#234D3A"),muted=Paint("#52665A"),paper=Paint("#F6F7F4"),line=Paint("#D6DED7"),light=Paint("#EEF4EA");
    readonly XDocument demo=Demo(); XDocument data; bool maps; int limit=100;
    readonly TextBox query=new TextBox(); readonly TextBlock hint=Text("",17),info=Text("",13),stats=Text("",15),status=Text("",13),toast=Text("",14);
    readonly StackPanel rows=new StackPanel(); readonly ScrollViewer scroll=new ScrollViewer();
    readonly CheckBox shared=new CheckBox{Content="맵 2개 이상",VerticalAlignment=VerticalAlignment.Center};
    readonly ComboBox sort=new ComboBox{VerticalContentAlignment=VerticalAlignment.Center,MinWidth=100};
    readonly HashSet<string> opened=new HashSet<string>(); Dictionary<string,string[]> groups;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.8)}; Button bgm,map;Border bubble;
    static TextBlock Text(string value,double size){return new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};}
    static Button Btn(string value,Action click){var b=new Button{Content=value};b.Click+=(s,e)=>click();return b;}
    static void Primary(Button b,bool active){b.Background=active?green:Brushes.White;b.Foreground=active?Brushes.White:ink;}
    static Border Box(UIElement child,Brush bg,double radius,Thickness padding){return new Border{Child=child,Background=bg,CornerRadius=new CornerRadius(radius),Padding=padding};}
    static void Place(DockPanel panel,UIElement child,Dock side){DockPanel.SetDock(child,side);panel.Children.Add(child);}
    static StackPanel Horizontal(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
    static void Gap(FrameworkElement el,double right){el.Margin=new Thickness(0,0,right,0);}
    static void Frame(Border b){b.BorderBrush=line;b.BorderThickness=new Thickness(1);}
    public Atlas(){
        Title="BGM Atlas · 도깨비의 세계";Width=1020;Height=760;MinWidth=630;MinHeight=460;WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Malgun Gothic");FontSize=15;Foreground=ink;Background=paper;
        data=File.Exists(db)?XDocument.Load(db):demo;
        var root=new Grid();Content=root;
        var layout=new DockPanel{MaxWidth=1020,Margin=new Thickness(28,0,28,0)};root.Children.Add(layout);
        var top=new DockPanel{Height=80,LastChildFill=false};var buttons=Horizontal();
        var help=Btn("사용 안내",ShowGuide);Gap(help,8);buttons.Children.Add(help);var upload=Btn("엑셀 불러오기",Import);Primary(upload,true);buttons.Children.Add(upload);Place(top,buttons,Dock.Right);
        var brand=Horizontal();var note=Text("♫",22);note.Foreground=Brushes.White;var logo=Box(note,green,8,new Thickness(10,2,10,2));Gap(logo,10);brand.Children.Add(logo);
        var brandName=new StackPanel();var name=Text("BGM Atlas",21);name.FontWeight=FontWeights.Bold;brandName.Children.Add(name);var team=Text("도깨비의 세계 사운드팀 전용 프로그램",12);team.Foreground=muted;brandName.Children.Add(team);brand.Children.Add(brandName);Place(top,brand,Dock.Left);
        var topBorder=new Border{Child=top,BorderBrush=line,BorderThickness=new Thickness(0,0,0,1)};Place(layout,topBorder,Dock.Top);
        var intro=new StackPanel{Margin=new Thickness(0,24,0,0)};var title=Text("맵 사운드 목록",36);title.FontWeight=FontWeights.Bold;intro.Children.Add(title);stats.Foreground=muted;intro.Children.Add(stats);Place(layout,intro,Dock.Top);
        var search=new Grid();query.BorderThickness=new Thickness(0);query.Background=Brushes.Transparent;query.FontSize=17;query.VerticalContentAlignment=VerticalAlignment.Center;search.Children.Add(query);hint.IsHitTestVisible=false;hint.Foreground=muted;search.Children.Add(hint);
        var searchBox=Box(search,Brushes.White,10,new Thickness(15,9,15,9));Frame(searchBox);searchBox.Margin=new Thickness(0,20,0,16);Place(layout,searchBox,Dock.Top);
        var toolbar=new DockPanel{LastChildFill=false};var modes=Horizontal();bgm=Btn("BGM별 보기",()=>Switch(false));map=Btn("맵별 보기",()=>Switch(true));Gap(bgm,8);modes.Children.Add(bgm);modes.Children.Add(map);Place(toolbar,modes,Dock.Left);
        var options=Horizontal();shared.FontSize=13;shared.Foreground=muted;Gap(shared,12);options.Children.Add(shared);sort.Items.Add("이름순");sort.Items.Add("맵 많은 순");sort.SelectedIndex=0;options.Children.Add(sort);Place(toolbar,options,Dock.Right);Place(layout,toolbar,Dock.Top);
        info.Margin=new Thickness(0,13,0,4);info.Foreground=muted;Place(layout,info,Dock.Top);status.Margin=new Thickness(0,12,0,16);status.Foreground=muted;Place(layout,status,Dock.Bottom);
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;scroll.Content=rows;layout.Children.Add(scroll);
        bubble=Box(toast,green,8,new Thickness(16,8,16,8));toast.Foreground=Brushes.White;bubble.VerticalAlignment=VerticalAlignment.Bottom;bubble.HorizontalAlignment=HorizontalAlignment.Center;bubble.Margin=new Thickness(0,0,0,20);bubble.Visibility=Visibility.Collapsed;root.Children.Add(bubble);
        timer.Tick+=(s,e)=>{bubble.Visibility=Visibility.Collapsed;timer.Stop();};query.TextChanged+=(s,e)=>Reset();shared.Checked+=(s,e)=>Reset();shared.Unchecked+=(s,e)=>Reset();sort.SelectionChanged+=(s,e)=>Reset();Switch(false);
    }
    void Reset(){limit=100;scroll.ScrollToTop();Render();}
    void Switch(bool mode){maps=mode;opened.Clear();string key=maps?"map":"bgm",value=maps?"bgm":"map";
        var pairs=data.Root.Elements("pair").ToArray();groups=pairs.GroupBy(p=>Attr(p,key)).ToDictionary(g=>g.Key,g=>g.Select(p=>Attr(p,value)).Distinct().OrderBy(s=>s,StringComparer.CurrentCultureIgnoreCase).ToArray());
        stats.Text=(data==demo?"예제 데이터  ·  ":"")+"BGM "+pairs.Select(p=>Attr(p,"bgm")).Distinct().Count()+"곡  ·  맵 "+pairs.Select(p=>Attr(p,"map")).Distinct().Count()+"개";
        status.Text=data==demo?"예제 목록 · 내 엑셀을 불러오면 실제 데이터로 전환됩니다.":Attr(data.Root,"file")+"  ·  마지막 업데이트 "+Attr(data.Root,"updated");
        query.Clear();hint.Text=maps?"맵 이름 검색":"BGM 이름 검색";System.Windows.Automation.AutomationProperties.SetName(query,hint.Text);shared.Visibility=maps?Visibility.Collapsed:Visibility.Visible;Primary(bgm,!maps);Primary(map,maps);
        int selected=sort.SelectedIndex;sort.Items[1]=maps?"BGM 많은 순":"맵 많은 순";sort.SelectedIndex=selected;Reset();}
    void Copy(string value){try{Clipboard.SetText(value);toast.Text="✓ 복사됨";}catch{toast.Text="클립보드를 사용할 수 없어요.";}bubble.Visibility=Visibility.Visible;timer.Stop();timer.Start();}
    void Render(){
        if(groups==null)return;hint.Visibility=query.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        string term=Norm(query.Text);var found=groups.Where(g=>Norm(g.Key).Contains(term)&&(maps||shared.IsChecked!=true||g.Value.Length>=2)).OrderByDescending(g=>sort.SelectedIndex==1?g.Value.Length:0).ThenBy(g=>g.Key,StringComparer.CurrentCultureIgnoreCase).ToList();
        info.Text="검색 결과 "+found.Count+"개";rows.Children.Clear();var panel=new StackPanel();var card=Box(panel,Brushes.White,12,new Thickness(0));Frame(card);rows.Children.Add(card);
        foreach(var group in found.Take(limit)){
            string key=group.Key;var values=group.Value;string unit=maps?"BGM":"맵";
            var section=new StackPanel();var head=new DockPanel();var count=Box(Text(unit+" "+values.Length,13),light,5,new Thickness(8,2,8,2));Place(head,count,Dock.Right);var label=Text("",15);label.FontWeight=FontWeights.SemiBold;head.Children.Add(label);
            var details=new StackPanel{Margin=new Thickness(35,0,18,16)};
            Action expand=()=>{bool on=opened.Contains(key);label.Text=(on?"▾   ":"▸   ")+key;details.Visibility=on?Visibility.Visible:Visibility.Collapsed;if(!on||details.Children.Count>0)return;
                var all=Btn(unit+" "+values.Length+"개 전체 복사",()=>Copy(string.Join(Environment.NewLine,values)));all.FontSize=13;all.HorizontalAlignment=HorizontalAlignment.Left;all.Margin=new Thickness(0,0,0,6);details.Children.Add(all);
                var chips=new System.Windows.Controls.Primitives.UniformGrid();Action<double> fit=w=>chips.Columns=Math.Max(1,(int)((w+6)/186));fit(Math.Max(180,scroll.ActualWidth-72));details.SizeChanged+=(s,e)=>fit(e.NewSize.Width);
                foreach(string v in values){var chip=Btn(v,()=>Copy(v));chip.Content=Text(v,15);chip.HorizontalContentAlignment=HorizontalAlignment.Left;chip.Background=Paint("#F8FAF7");chip.Margin=new Thickness(0,0,6,6);chip.ToolTip=v+" 복사";chips.Children.Add(chip);}details.Children.Add(chips);};
            var toggle=Btn("",()=>{if(!opened.Remove(key))opened.Add(key);expand();});toggle.Content=head;toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;toggle.BorderThickness=new Thickness(0);toggle.Padding=new Thickness(18,14,18,14);section.Children.Add(toggle);section.Children.Add(details);expand();panel.Children.Add(new Border{Child=section,BorderBrush=line,BorderThickness=new Thickness(0,panel.Children.Count==0?0:1,0,0)});
        }
        if(found.Count==0)panel.Children.Add(new TextBlock{Text="일치하는 이름이 없어요. 검색어나 보기 방향을 확인해 주세요.",Margin=new Thickness(24)});
        if(found.Count>limit){var more=Btn("더 보기",()=>{limit+=100;Render();});more.HorizontalAlignment=HorizontalAlignment.Left;rows.Children.Add(more);}
    }
    Window Dialog(string title,int width,int height){return new Window{Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=width,Height=height,MinWidth=400,MinHeight=280,FontFamily=FontFamily,FontSize=15,Foreground=ink,Background=Brushes.White};}
    void ShowGuide(){var dlg=Dialog("사용 안내",620,390);var panel=new DockPanel{Margin=new Thickness(24)};dlg.Content=panel;var done=Btn("확인",()=>dlg.Close());Primary(done,true);done.HorizontalAlignment=HorizontalAlignment.Left;Place(panel,done,Dock.Bottom);var words=new StackPanel();var title=Text("사용 안내",24);title.FontWeight=FontWeights.Bold;words.Children.Add(title);foreach(string part in Guide.Split(new[]{"\r\n\r\n"},StringSplitOptions.None)){var ls=part.Split(new[]{"\r\n"},StringSplitOptions.None);var h=Text(ls[0],16);h.Margin=new Thickness(0,13,0,3);h.FontWeight=FontWeights.Bold;words.Children.Add(h);if(ls.Length>1)words.Children.Add(Text(ls[1],15));}panel.Children.Add(new ScrollViewer{Content=words,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});dlg.ShowDialog();}
    class Mapping {
        public Sheet Sheet; public CheckBox Use=new CheckBox(); public TextBox Row=new TextBox{Width=62}; public ComboBox[] Fields={new ComboBox{Width=175},new ComboBox{Width=175}}; public TextBlock Sample=Text("",13);
        public string Column(int i){return Convert.ToString(Fields[i].SelectedValue);}
        public int Number(){int n;return int.TryParse(Row.Text,out n)?n:0;}
        public Dictionary<string,string> Header(){Dictionary<string,string> h;return Sheet.Rows.TryGetValue(Number(),out h)?h:new Dictionary<string,string>();}
    }
    Mapping AddSheet(StackPanel parent,Sheet sheet,int sheetCount,Action invalidate){
        var m=new Mapping{Sheet=sheet};var prior=data.Root.Elements("sheet").FirstOrDefault(x=>Attr(x,"name")==sheet.Name);
        var cols=sheet.Rows.Values.SelectMany(r=>r.Keys).Distinct().OrderBy(c=>c.Length).ThenBy(c=>c).ToList();int n=sheet.Rows.First().Key;
        string[] titles={Attr(prior,"bgm"),Attr(prior,"map")};string[] restored=null;
        if(prior!=null&&titles.All(t=>t.Length>0))foreach(var row in sheet.Rows.OrderByDescending(r=>r.Key.ToString()==Attr(prior,"row"))){
            var matches=titles.Select(t=>row.Value.Where(x=>x.Value.Trim()==t).Select(x=>x.Key).ToArray()).ToArray();
            if(matches.All(a=>a.Length==1)&&matches[0][0]!=matches[1][0]){restored=matches.Select(a=>a[0]).ToArray();n=row.Key;break;}
        }
        string[] patterns={"bgm|배경음|음악|music|soundtrack","map|맵|지도|stage|스테이지"};
        Func<Dictionary<string,string>,string[]> guess=h=>patterns.Select(p=>h.FirstOrDefault(x=>Regex.IsMatch(x.Value,p,RegexOptions.IgnoreCase)).Key).ToArray();
        bool detected=false;if(restored==null)foreach(var row in sheet.Rows.Take(50)){var g=guess(row.Value);if(g.All(c=>c!=null)&&g[0]!=g[1]){n=row.Key;detected=true;break;}}
        m.Use.Content=sheet.Name;m.Use.IsChecked=data.Root.Elements("sheet").Any()?restored!=null&&Attr(prior,"use")=="1":detected||sheetCount==1;m.Use.FontWeight=FontWeights.Bold;m.Row.Text=n.ToString();
        var stack=new StackPanel{Margin=new Thickness(0,10,0,10)};stack.Children.Add(m.Use);var controls=new WrapPanel{Margin=new Thickness(0,8,0,5)};stack.Children.Add(controls);
        Action<string,Control> field=(title,control)=>{var label=Text(title,14);Gap(label,5);controls.Children.Add(label);Gap(control,12);controls.Children.Add(control);};
        field("제목 행",m.Row);field("BGM 열",m.Fields[0]);field("맵 열",m.Fields[1]);stack.Children.Add(m.Sample);m.Sample.Foreground=muted;parent.Children.Add(stack);
        Action sample=()=>{var a=m.Column(0);var b=m.Column(1);var first=sheet.Rows.FirstOrDefault(r=>r.Key>m.Number()&&r.Value.ContainsKey(a)&&r.Value.ContainsKey(b));m.Sample.Text=first.Value==null?"두 열에 모두 값이 있는 행이 없어요.":"미리보기 · "+first.Value[a]+" → "+first.Value[b];invalidate();};
        Action fill=()=>{var header=m.Header();var g=(m.Number()==n?restored:null)??guess(header);for(int i=0;i<2;i++){var f=m.Fields[i];f.DisplayMemberPath="Value";f.SelectedValuePath="Key";f.ItemsSource=cols.Select(c=>new KeyValuePair<string,string>(c,c+" · "+Sheet.Val(header,c))).ToList();f.SelectedValue=g[i]??cols[i];}sample();};fill();
        foreach(var f in m.Fields)f.SelectionChanged+=(o,e)=>sample();m.Row.TextChanged+=(o,e)=>fill();m.Use.Checked+=(o,e)=>invalidate();m.Use.Unchecked+=(o,e)=>invalidate();return m;
    }
    void Import(){try{
        var picker=new OpenFileDialog{Filter="Excel (*.xlsx)|*.xlsx"};if(picker.ShowDialog(this)!=true)return;var sheets=Sheet.Read(picker.FileName).ToList();if(sheets.Count==0)throw new InvalidDataException("사용 가능한 시트가 없습니다.");
        var dlg=Dialog("엑셀 가져오기",740,500);var panel=new DockPanel{Margin=new Thickness(24)};dlg.Content=panel;
        var title=Text("엑셀 가져오기",24);title.FontWeight=FontWeights.Bold;Place(panel,title,Dock.Top);Place(panel,Text(Path.GetFileName(picker.FileName),15),Dock.Top);
        var footer=new StackPanel();Place(panel,footer,Dock.Bottom);var diff=Text("",14);diff.Margin=new Thickness(0,8,0,8);footer.Children.Add(diff);var actions=Horizontal();actions.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(actions);
        var cancel=Btn("취소",()=>dlg.Close());Gap(cancel,8);actions.Children.Add(cancel);var confirm=new Button{Content="변경 확인"};actions.Children.Add(confirm);
        var content=new StackPanel();panel.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        XElement next=null;Action reset=()=>{next=null;confirm.Content="변경 확인";Primary(confirm,false);diff.Text="";};
        var mappings=sheets.Select(sh=>AddSheet(content,sh,sheets.Count,reset)).ToList();
        confirm.Click+=(sender,args)=>{try{
            if(next!=null){Directory.CreateDirectory(folder);bool first=!File.Exists(db);string tmp=Path.Combine(folder,Guid.NewGuid()+".tmp");try{new XDocument(next).Save(tmp);if(first)File.Move(tmp,db);else File.Replace(tmp,db,null);}finally{if(File.Exists(tmp))File.Delete(tmp);}data=new XDocument(next);Switch(maps);dlg.Close();if(first)ShowGuide();return;}
            var draft=new XElement("atlas",new XAttribute("file",Path.GetFileName(picker.FileName)),new XAttribute("updated",DateTime.Now.ToString("yyyy-MM-dd HH:mm")));int duplicates=0,skipped=0;var pairs=new HashSet<Tuple<string,string>>();
            foreach(var m in mappings){var a=m.Column(0);var b=m.Column(1);bool use=m.Use.IsChecked==true;var h=m.Header();draft.Add(new XElement("sheet",new XAttribute("name",m.Sheet.Name),new XAttribute("use",use?1:0),new XAttribute("row",m.Number()),new XAttribute("bgm",Sheet.Val(h,a).Trim()),new XAttribute("map",Sheet.Val(h,b).Trim())));if(!use)continue;
                if(m.Number()<1||a==b)throw new InvalidDataException(m.Sheet.Name+"의 제목 행과 두 열을 확인해 주세요.");
                foreach(var row in m.Sheet.Rows.Where(r=>r.Key>m.Number())){var x=Sheet.Val(row.Value,a);var y=Sheet.Val(row.Value,b);if(x==""||y==""){skipped++;continue;}if(pairs.Add(Tuple.Create(x,y)))draft.Add(Pair(x,y));else duplicates++;}
            }
            if(pairs.Count==0)throw new InvalidDataException("가져올 연결이 없어요. 시트와 열을 확인해 주세요.");
            var previous=new HashSet<Tuple<string,string>>();if(data!=demo)foreach(var p in data.Root.Elements("pair"))previous.Add(Tuple.Create(Attr(p,"bgm"),Attr(p,"map")));
            diff.Text=String.Format("연결 {0}개 · 추가 {1}개 · 삭제 {2}개\n중복 {3}행 통합 · 값 누락 {4}행 제외",pairs.Count,pairs.Except(previous).Count(),previous.Except(pairs).Count(),duplicates,skipped);next=draft;confirm.Content="적용하고 저장";Primary(confirm,true);
        }catch(Exception error){diff.Text=error.Message;}};
        dlg.ShowDialog();
    }catch(Exception error){MessageBox.Show(this,error.Message,"엑셀 가져오기");}}
    [STAThread] static void Main(){using(var gate=new Mutex(false,@"Local\DokkaebiBgmAtlasNative")){
        try{if(!gate.WaitOne(0)){MessageBox.Show("BGM Atlas가 이미 실행 중입니다.");return;}}catch(AbandonedMutexException){}
        try{var app=new Application();using(var res=typeof(Atlas).Assembly.GetManifestResourceStream("Theme.xaml"))app.Resources=(ResourceDictionary)XamlReader.Load(res);app.Run(new Atlas());}catch(Exception error){MessageBox.Show(error.Message,"BGM Atlas");}finally{gate.ReleaseMutex();}
    }}
}
