using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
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

internal class Atlas : Form {
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DokkaebiSound","BGMAtlas");
    static readonly string db=Path.Combine(folder,"atlas-data.xml");
    static readonly Color ink=Color.FromArgb(33,69,51);
    const string Guide="1. 엑셀 불러오기\r\n최신 엑셀 파일을 열고 사용하세요, excel이 최신화되면 다시 엑셀 불러오기하고 사용하세요\r\n\r\n2. 문자열로 찾고, 복사까지\r\nBGM별로, 맵별로 검색할 수 있습니다. 클릭 시 문자열 복사도 됩니다\r\n\r\n3. 끝.";
    XDocument data; TextBox query=new TextBox();CheckBox shared=new CheckBox();ComboBox sort=new ComboBox();
    ListView list=new ListView();Label info=new Label(),status=new Label();bool maps;
    Button bgm,map;HashSet<string> open=new HashSet<string>();Dictionary<string,string[]> groups;
    static Button Btn(string label,EventHandler click){var b=new Button{Text=label,AutoSize=true,FlatStyle=FlatStyle.System};b.Click+=click;return b;}
    static FlowLayoutPanel Bar(){return new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty};}
    static Label LabelOf(string text){return new Label{Text=text,AutoSize=true,Margin=new Padding(4,7,6,4)};}
    static XElement Pair(string a,string b){return new XElement("pair",new XAttribute("bgm",a),new XAttribute("map",b));}
    static string Attr(XElement e,string a){return e==null?"":(string)e.Attribute(a)??"";}
    static XDocument Demo(){return new XDocument(new XElement("atlas",Pair("Forest_Day","시작의 숲"),Pair("Forest_Day","이끼 오솔길"),Pair("Forest_Night","시작의 숲"),Pair("Town_Theme","마을 광장")));}
    static string Norm(string s){return Regex.Replace(s.Normalize(NormalizationForm.FormKC),@"[\s_-]+","").ToLowerInvariant();}
    public Atlas(){
        Text="BGM Atlas · 도깨비의 세계";Font=new Font("Malgun Gothic",10);ForeColor=ink;BackColor=Color.White;Size=new Size(850,690);MinimumSize=new Size(640,430);StartPosition=FormStartPosition.CenterScreen;
        data=File.Exists(db)?XDocument.Load(db):Demo();
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),RowCount=7,ColumnCount=1};Controls.Add(root);
        for(int i=0;i<7;i++)root.RowStyles.Add(new RowStyle(i==5?SizeType.Percent:SizeType.AutoSize,i==5?100:0));
        var top=Bar();top.Controls.Add(new Label{Text="BGM Atlas",Font=new Font(Font.FontFamily,20,FontStyle.Bold),AutoSize=true});top.Controls.Add(LabelOf("도깨비의 세계 사운드팀 전용 프로그램"));root.Controls.Add(top,0,0);
        var actions=Bar();actions.Controls.Add(Btn("엑셀 불러오기",Import));actions.Controls.Add(Btn("사용 안내",(s,e)=>ShowGuide()));root.Controls.Add(actions,0,1);
        query.Dock=DockStyle.Fill;query.AccessibleName="이름 검색";query.TextChanged+=(s,e)=>Render();root.Controls.Add(query,0,2);
        var tools=Bar();bgm=Btn("BGM별 보기",(s,e)=>Switch(false));map=Btn("맵별 보기",(s,e)=>Switch(true));tools.Controls.AddRange(new Control[]{bgm,map});
        shared.Text="맵 2개 이상";shared.AutoSize=true;shared.CheckedChanged+=(s,e)=>Render();tools.Controls.Add(shared);
        sort.DropDownStyle=ComboBoxStyle.DropDownList;sort.Items.AddRange(new[]{"이름순","연결 많은 순"});sort.SelectedIndex=0;sort.SelectedIndexChanged+=(s,e)=>Render();tools.Controls.Add(sort);root.Controls.Add(tools,0,3);
        info.AutoSize=true;root.Controls.Add(info,0,4);list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.GridLines=true;list.MultiSelect=false;list.Columns.Add("이름",490);list.Columns.Add("사용처",190);list.HeaderStyle=ColumnHeaderStyle.Nonclickable;
        list.MouseClick+=(s,e)=>ActivateRow(list.GetItemAt(e.X,e.Y));list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter&&list.SelectedItems.Count>0){e.Handled=true;ActivateRow(list.SelectedItems[0]);}};root.Controls.Add(list,0,5);
        status.AutoSize=true;root.Controls.Add(status,0,6);Switch(false);
    }
    void ShowGuide(){MessageBox.Show(this,Guide,"사용 안내",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    void Switch(bool value){maps=value;open.Clear();query.Clear();bgm.Enabled=value;map.Enabled=!value;shared.Visible=!value;Index();Render();}
    void Index(){string a=maps?"map":"bgm",b=maps?"bgm":"map";groups=data.Root.Elements("pair").GroupBy(p=>Attr(p,a)).ToDictionary(g=>g.Key,g=>g.Select(p=>Attr(p,b)).Distinct().OrderBy(s=>s,StringComparer.CurrentCultureIgnoreCase).ToArray());}
    void Render(){if(groups==null)return;var filtered=groups.Where(g=>Norm(g.Key).Contains(Norm(query.Text))&&(maps||!shared.Checked||g.Value.Length>=2));var ordered=filtered.OrderByDescending(g=>sort.SelectedIndex==1?g.Value.Length:0).ThenBy(g=>g.Key,StringComparer.CurrentCultureIgnoreCase).ToList();
        list.BeginUpdate();try{list.Items.Clear();foreach(var g in ordered){AddRow((open.Contains(g.Key)?"▾  ":"▸  ")+g.Key,(maps?"BGM ":"맵 ")+g.Value.Length,0,g.Key);if(open.Contains(g.Key)){AddRow("     전체 복사",g.Value.Length+"개",1,g.Key);foreach(string v in g.Value)AddRow("       "+v,"클릭하여 복사",2,v);}}}finally{list.EndUpdate();}
        info.Text=(File.Exists(db)?"":"예제 데이터  ·  ")+"검색 결과 "+ordered.Count+"개";status.Text=Attr(data.Root,"file")+"  "+Attr(data.Root,"updated");
    }
    void AddRow(string name,string detail,int kind,string value){var r=new ListViewItem(name);r.SubItems.Add(detail);r.Tag=Tuple.Create(kind,value);if(kind!=0)r.BackColor=Color.FromArgb(244,248,243);list.Items.Add(r);}
    void ActivateRow(ListViewItem item){if(item==null)return;var t=(Tuple<int,string>)item.Tag;if(t.Item1==0){int y=item.Index;if(!open.Remove(t.Item2))open.Add(t.Item2);Render();if(y<list.Items.Count)list.Items[y].EnsureVisible();return;}try{Clipboard.SetText(t.Item1==1?String.Join(Environment.NewLine,groups[t.Item2]):t.Item2);status.Text="✓ 복사됨";}catch(Exception e){MessageBox.Show(e.Message);}}
    void Import(object sender,EventArgs e){try{using(var picker=new OpenFileDialog{Filter="Excel (*.xlsx)|*.xlsx"}){if(picker.ShowDialog(this)!=DialogResult.OK)return;
        var sheets=Sheet.Read(picker.FileName).ToList();if(sheets.Count==0)throw new InvalidDataException("사용 가능한 시트가 없습니다.");
        using(var dlg=new Form{Text="엑셀 가져오기",Font=Font,Size=new Size(760,420),StartPosition=FormStartPosition.CenterParent}){
            var grid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false};
            grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="사용",FillWeight=40});grid.Columns.Add("sheet","시트");grid.Columns[1].ReadOnly=true;grid.Columns.Add("row","제목 행");grid.Columns.Add(new DataGridViewComboBoxColumn{HeaderText="BGM 열"});grid.Columns.Add(new DataGridViewComboBoxColumn{HeaderText="맵 열"});
            Action<int,bool> fill=(i,initial)=>{var sh=sheets[i];var line=grid.Rows[i];var prior=data.Root.Elements("sheet").FirstOrDefault(x=>Attr(x,"name")==sh.Name);int n;if(!int.TryParse(Convert.ToString(line.Cells[2].Value),out n))n=sh.Rows.First().Key;
                Func<Dictionary<string,string>,string,string> byTitle=(r,title)=>{var matches=r.Where(x=>title!=""&&x.Value.Trim()==title).ToArray();return matches.Length==1?matches[0].Key:null;};
                bool remembered=false;string a=null,b=null;
                if(initial&&prior!=null){int previousHeader;int.TryParse(Attr(prior,"row"),out previousHeader);foreach(var row in sh.Rows.OrderByDescending(x=>x.Key==previousHeader)){a=byTitle(row.Value,Attr(prior,"bgm"));b=byTitle(row.Value,Attr(prior,"map"));if(a!=null&&b!=null&&a!=b){n=row.Key;remembered=true;break;}}}
                if(initial&&!remembered){foreach(var row in sh.Rows.Take(50)){if(row.Value.Values.Any(t=>Regex.IsMatch(t,"bgm|배경음|음악|music|soundtrack",RegexOptions.IgnoreCase))&&row.Value.Values.Any(t=>Regex.IsMatch(t,"map|맵|지도|stage|스테이지",RegexOptions.IgnoreCase))){n=row.Key;break;}}}
                Dictionary<string,string> header;if(!sh.Rows.TryGetValue(n,out header))header=new Dictionary<string,string>();
                var cols=sh.Rows.Values.SelectMany(r=>r.Keys).Distinct().OrderBy(c=>c.Length).ThenBy(c=>c).ToList();
                if(!remembered){a=header.FirstOrDefault(x=>Regex.IsMatch(x.Value,"bgm|배경음|음악|music|soundtrack",RegexOptions.IgnoreCase)).Key;b=header.FirstOrDefault(x=>Regex.IsMatch(x.Value,"map|맵|지도|stage|스테이지",RegexOptions.IgnoreCase)).Key;}
                if(initial)line.Cells[0].Value=data.Root.Elements("sheet").Any()?remembered&&Attr(prior,"use")=="1":(sheets.Count==1||(a!=null&&b!=null));
                line.Cells[2].Value=n;
                for(int k=0;k<2;k++){var cell=(DataGridViewComboBoxCell)line.Cells[3+k];cell.Value=null;cell.Items.Clear();foreach(string c in cols)cell.Items.Add(c+" · "+Sheet.Val(header,c));string chosen=(k==0?a:b)??cols[k];cell.Value=chosen+" · "+Sheet.Val(header,chosen);}
            };
            for(int i=0;i<sheets.Count;i++){grid.Rows.Add(false,sheets[i].Name,sheets[i].Rows.First().Key);fill(i,true);}
            grid.CellEndEdit+=(s,ev)=>{if(ev.ColumnIndex==2)fill(ev.RowIndex,false);};dlg.Controls.Add(grid);var ok=Btn("변경 확인",null);ok.Dock=DockStyle.Bottom;ok.Height=38;ok.Click+=(s,ev)=>{grid.EndEdit();dlg.DialogResult=DialogResult.OK;};dlg.Controls.Add(ok);
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            var next=new XElement("atlas",new XAttribute("file",Path.GetFileName(picker.FileName)),new XAttribute("updated",DateTime.Now.ToString("yyyy-MM-dd HH:mm")));
            var pairs=new HashSet<Tuple<string,string>>();int duplicates=0,skipped=0;
            for(int i=0;i<sheets.Count;i++){var sh=sheets[i];var cells=grid.Rows[i].Cells;bool use=Convert.ToBoolean(cells[0].Value);int n=Convert.ToInt32(cells[2].Value);string a=cells[3].Value.ToString().Split(' ')[0],b=cells[4].Value.ToString().Split(' ')[0];Dictionary<string,string> header;if(!sh.Rows.TryGetValue(n,out header))header=new Dictionary<string,string>();
                next.Add(new XElement("sheet",new XAttribute("name",sh.Name),new XAttribute("use",use?1:0),new XAttribute("row",n),new XAttribute("bgm",Sheet.Val(header,a).Trim()),new XAttribute("map",Sheet.Val(header,b).Trim())));
                if(!use)continue;if(n<1||a==b)throw new InvalidDataException(sh.Name+"의 제목 행과 열을 확인하세요.");
                foreach(var row in sh.Rows.Where(r=>r.Key>n)){string x=Sheet.Val(row.Value,a),y=Sheet.Val(row.Value,b);if(x==""||y==""){skipped++;continue;}if(pairs.Add(Tuple.Create(x,y)))next.Add(Pair(x,y));else duplicates++;}
            }
            if(pairs.Count==0)throw new InvalidDataException("가져올 연결이 없습니다.");
            bool first=!File.Exists(db);var old=new HashSet<Tuple<string,string>>();if(!first)foreach(var p in data.Root.Elements("pair"))old.Add(Tuple.Create(Attr(p,"bgm"),Attr(p,"map")));
            string summary=String.Format("연결 {0}개 · 추가 {1}개 · 삭제 {2}개\r\n중복 {3}행 통합 · 값 누락 {4}행 제외\r\n\r\n목록에 적용할까요?",pairs.Count,pairs.Except(old).Count(),old.Except(pairs).Count(),duplicates,skipped);
            if(MessageBox.Show(this,summary,"변경 확인",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            Directory.CreateDirectory(folder);string tmp=Path.Combine(folder,Guid.NewGuid()+".tmp");try{new XDocument(next).Save(tmp);if(first)File.Move(tmp,db);else File.Replace(tmp,db,null);}finally{if(File.Exists(tmp))File.Delete(tmp);}
            data=new XDocument(next);Switch(maps);if(first)ShowGuide();
        }}
    }catch(Exception error){MessageBox.Show(this,error.Message,"엑셀 가져오기");}}
    [STAThread] static void Main(){using(var gate=new Mutex(false,@"Local\DokkaebiBgmAtlasNative")){try{if(!gate.WaitOne(0)){MessageBox.Show("BGM Atlas가 이미 실행 중입니다.");return;}}catch(AbandonedMutexException){}try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Atlas());}catch(Exception error){MessageBox.Show(error.Message,"BGM Atlas");}finally{gate.ReleaseMutex();}}}
}
