// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;

sealed class State {
 public bool active,has,accepted;
 public int pid,level=-1,seed;
 public string note="",lastKept="";
 public DateTime verifiedAt;
 public static State From(string file,int requestPid,DateTime started){
  var s=new State{pid=requestPid};
  if(!File.Exists(file)||requestPid<=0)return s;
  using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
  using(var sr=new StreamReader(stream)) {
   string line;
   while((line=sr.ReadLine())!=null){
    var a=line.Split('\t');int id,n,m,k;
    if(a.Length!=6||!Int32.TryParse(a[1],out id)||id!=requestPid||!Int32.TryParse(a[3],out n)||!Int32.TryParse(a[4],out m)||!Int32.TryParse(a[5],out k))continue;
    DateTime eventTime;
    if(!DateTime.TryParseExact(a[0],"yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out eventTime)||eventTime<started)continue;
    if(a[2]=="active")s=new State{pid=id,active=n==19&&m==141&&k==3};
    if(a[2]=="unknown-caller"||a[2]=="unloaded"||a[2]=="unsupported"||a[2].EndsWith("failed"))s=new State{pid=id,note=a[2]};
    if(!s.active)continue;
    if(a[2]=="profile"||a[2]=="continue"){
     if(s.level!=m||s.seed!=k||n==0)s.accepted=false;
     s.has=n==1&&m>=0&&m<10;s.level=m;s.seed=k;
     s.verifiedAt=eventTime;
     if(a[2]=="continue")s.accepted=s.has;
    }
    if(a[2]=="kept"&&n==1 && a[0].Length>=19)s.lastKept=a[0].Substring(11,8);
   }
  }
  return s;
 }
 public string Summary { get {
  if (!active) return pid==0 ? L.T("Game closed","遊戲已關閉") :
    L.T("Protection not confirmed. Stay in this run.","尚未確認保護，請先不要退出場次。");
  if (!has) return L.T("Protection active · Waiting for run data","保護已啟用 · 等待場次資料");
  return L.T("Protected · Last seen arena ","保護已啟用 · 最近確認第 ")+(level+1)+L.T(" / 10"," 關 / 10");
 }}
}

sealed class Snapshot {
 public const string Slot="KntSlotSaveFile-19", Profile="KntProfileSaveFile";
 public static readonly string[] Names={Slot,Profile,Profile+"-BCK-0",Profile+"-BCK-1"};
 public Pair[] parts;
 public string dir;
 public int level=-1,seed=0;
 public string label="";
 public string Id{get{return parts[0].id;}}
 public string Fingerprint{get{return String.Join("\n",parts.Select(p=>p.id));}}
 public static Snapshot Read(string remote){
   if (Directory.Exists(remote)&&(File.GetAttributes(remote)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folder");
   var result=new Snapshot{parts=Names.Select(n=>Pair.Read(Path.Combine(remote,n))).ToArray()};
   if(result.parts.Any(p=>p==null))throw new IOException(L.T("Waiting for a complete slot and profile set","等待玩家資料與第 19 槽寫入完整"));
   return result;
 }
 public static Snapshot Load(string path,string vault) {
   if(Path.GetDirectoryName(Path.GetFullPath(path))!=Path.GetFullPath(vault)||!Path.GetFileName(path).StartsWith("Run-") || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(L.T("Invalid archive path","封存路徑不符"));
   var manifest=Path.Combine(path,"manifest.txt");
   if((File.GetAttributes(manifest)&FileAttributes.ReparsePoint)!=0||new FileInfo(manifest).Length>4096)throw new IOException("Invalid manifest");
   var m=File.ReadAllLines(manifest);
   if(m.Length!=9||m[0]!=Game.Header||m[8]!="complete")throw new IOException(L.T("Wrong account or archive format","封存來源不符"));
   var result=Read(path);
   if(!result.parts.Select(p=>p.id).SequenceEqual(m.Skip(4).Take(4)))throw new IOException(L.T("Archive verification failed","封存驗證失敗"));
   if(!Int32.TryParse(m[1],out result.level)||result.level < -1||result.level>9||!Int32.TryParse(m[2],out result.seed))throw new IOException("Invalid arena");
   result.dir=path;result.label=m[3];
   return result;
 }
 public void Save(string vault,string kind){
   if(kind.Contains("\n")||kind.Contains("\r"))throw new IOException(L.T("Invalid label","標籤不符"));
   Directory.CreateDirectory(vault);
   string tag=Guid.NewGuid().ToString("N").Substring(0,8);
   string tmp=Path.Combine(vault,"writing-"+tag);
   dir=Path.Combine(vault,"Run-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+tag);
   Directory.CreateDirectory(tmp);
   for(int i=0;i<parts.Length;i++)parts[i].Save(Path.Combine(tmp,Names[i]));
   if(Read(tmp).Fingerprint!=Fingerprint)throw new IOException(L.T("Archive copy failed verification","備份副本不一致"));
   File.WriteAllLines(Path.Combine(tmp,"manifest.txt"),new[]{Game.Header,level.ToString(),seed.ToString(),kind}.Concat(parts.Select(p=>p.id)).Concat(new[]{"complete"}),Encoding.UTF8);
   Directory.Move(tmp,dir);
   label=kind;
 }
 public void Describe(int newLevel,int newSeed) {
   if(level>=0||newLevel<0||newLevel>9)return;
   string m=Path.Combine(dir,"manifest.txt");
   var a=File.ReadAllLines(m);
   if(a.Length!=9||!a.Skip(4).Take(4).SequenceEqual(parts.Select(p=>p.id)))return;
   a[1]=newLevel.ToString();a[2]=newSeed.ToString();
   string t=Path.Combine(dir,"metadata-"+Guid.NewGuid().ToString("N")+".tmp");
   File.WriteAllLines(t,a,Encoding.UTF8);File.Replace(t,m,null);level=newLevel;seed=newSeed;
 }
 public string Display(string live){
   string levelLabel=level>=0&&level<10?L.T("Arena ","第 ")+(level+1)+L.T(""," 關"):L.T("Arena pending","關卡待確認");
   string localized=label=="auto"?L.T("Automatic","自動備份"):label=="manual"?L.T("Manual","手動備份"):label=="safety"?L.T("Before restore","還原前"):"";
   return Directory.GetCreationTime(dir).ToString("MM/dd HH:mm:ss")+"    "+levelLabel+"    "+localized+"   "+Id.Substring(0,8)+(Id==live?L.T("    Current","    目前"):"");
 }
}
sealed class Archive {
 public readonly string remote,vault,log;
 public string last="",candidate="",status=L.T("Reading","讀取中");
 int stable;
 string lastStamp="",lastDescription="";
 DateTime pollBy;
 string Stamp() {
   var key=new StringBuilder();
   foreach(var name in Snapshot.Names)foreach(var file in new[]{"data.save","index.save"}){
     var f=new FileInfo(Path.Combine(remote,name,file));
     if(!f.Exists)return "";
     key.Append(f.Length).Append('/').Append(f.LastWriteTimeUtc.Ticks).Append(';');
   }
   return key.ToString();
 }
 bool Describe(State state){
   if(!state.has||state.level<0||state.level>9||last==""||lastDescription==last)return false;
   if(state.verifiedAt<File.GetLastWriteTime(Path.Combine(remote,Snapshot.Slot,"index.save")))return false;
   var newest=Folders().FirstOrDefault();if(newest==null)return false;
   var s=Snapshot.Load(newest,vault);
   if(s.Id!=last)return false;
   lastDescription=s.Id;
   if(s.level>=0)return false;
   s.Describe(state.level,state.seed);Log("label\t"+Path.GetFileName(newest)+"\t"+state.level+"\t"+state.seed);return true;
 }
 public Archive(string root,string folder){
   remote=root;vault=Path.GetFullPath(folder);Directory.CreateDirectory(vault);
   log=Path.Combine(vault,"history.tsv");
   var d=Folders().FirstOrDefault();
   if(d!=null){try{last=Snapshot.Load(d,vault).Id;}catch(IOException){}}
 }
 public void Log(string e){File.AppendAllText(log,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"\t"+e+Environment.NewLine);}
 public string[] Folders(){return Directory.GetDirectories(vault,"Run-*").OrderByDescending(x=>x).ToArray();}
 public bool Ready{get{return stable>=4;}}
 public bool Tick(State state){
  try {
   var fingerprint=Stamp();
   if(Ready && candidate!="" && fingerprint!="" && lastStamp==fingerprint && DateTime.UtcNow<pollBy)
    {status=L.T("Archived","目前已封存");return Describe(state);}
   lastStamp=fingerprint;pollBy=DateTime.UtcNow.AddSeconds(30);
   var snap=Snapshot.Read(remote);
   if(fingerprint==""||fingerprint!=Stamp())throw new IOException(L.T("Waiting for writes","等待存檔寫入完成"));
   if(candidate!=snap.Fingerprint){candidate=snap.Fingerprint;stable=1;status=L.T("Checking stability","確認存檔是否寫完");return false;}
   if(stable<4)stable++;
   if(!Ready)return false;
   if(last==snap.Id){status=L.T("Archived","目前已封存");return Describe(state);}
   // Do not infer a new level from a stale menu entry.
   if(state.has && state.verifiedAt>=File.GetLastWriteTime(Path.Combine(remote,Snapshot.Slot,"index.save"))){
       snap.level=state.level;snap.seed=state.seed;
   }
   snap.Save(vault,"auto");last=snap.Id;Log("backup\t"+Path.GetFileName(snap.dir));status=L.T("Auto-archived","已自動封存");return true;
  }catch(Exception e){stable=0;candidate="";lastStamp="";status=e.Message;return false;}
 }
 public Snapshot Capture(State current,string reason) {
    var snap=Snapshot.Read(remote);
    if(!Ready||candidate!=snap.Fingerprint||last!=snap.Id)throw new IOException(L.T("Files changed. Please wait.","檔案有變化，請稍候"));
    if(current.has&&current.verifiedAt>=File.GetLastWriteTime(Path.Combine(remote,Snapshot.Slot,"index.save"))){snap.level=current.level;snap.seed=current.seed;}
    snap.Save(vault,reason);
    Log("saved\t"+Path.GetFileName(snap.dir));return snap;
 }
}
