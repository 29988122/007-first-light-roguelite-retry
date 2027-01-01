// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;

public static partial class LocalSteam {
 internal static void WriteChecked(IDictionary<string,byte[]> target) {
  if(p==IntPtr.Zero||target.Count<2||target.Count%2!=0)throw new IOException(L.T("Open Steam first.","沒有開啟 Steam"));
  var keys=Snapshot.Names.SelectMany(n=>new[]{n+"/data.save",n+"/index.save"});
  foreach(var a in target)if(!keys.Contains(a.Key)||a.Value==null||a.Value.Length<1||a.Value.Length>8388608)throw new IOException(L.T("Wrong slot.","槽位不符"));
  if(SteamAPI_ISteamRemoteStorage_BeginFileWriteBatch(p)==0)throw new IOException(L.T("Steam is busy.","Steam 忙碌中"));
  try{
    foreach(string key in keys)if(target.ContainsKey(key)){
     byte[] bytes=target[key];
     if(Hash(Read(key))!=Hash(bytes)&&SteamAPI_ISteamRemoteStorage_FileWrite(p,key,bytes,bytes.Length)==0)throw new IOException(L.T("Steam rejected the write to ","Steam 未接受寫入 ")+key);
    }
  }finally{if(SteamAPI_ISteamRemoteStorage_EndFileWriteBatch(p)==0)throw new IOException(L.T("Steam batch incomplete.","Steam 批次未完成"));}
 }
}
sealed class Recovery {
 public static int Pid(){return Game.Pid();}
 public static bool CanSwitch(State state,Snapshot target){
   return state.active && state.has && state.accepted && state.pid>0 && state.level>=0 && state.level<10 && state.seed==target.seed && state.level==target.level;
 }
 public static Dictionary<string,byte[]> Files(Snapshot source,bool slotOnly){
    var res=new Dictionary<string,byte[]>();
    for(int i=0;i<(slotOnly?1:Snapshot.Names.Length);i++){
      res.Add(Snapshot.Names[i]+"/data.save",source.parts[i].data);
      res.Add(Snapshot.Names[i]+"/index.save",source.parts[i].index);
    }
    return res;
 }
 // An interrupted operation is rolled back only if the observed bytes
 // still belong to the two versions involved in this transaction.
 public static void Transaction(Dictionary<string,byte[]> old,Dictionary<string,byte[]> desired,Func<string,byte[]> read,Action<Dictionary<string,byte[]>> write,Action check){
   if(old.Count!=desired.Count||desired.Keys.Except(old.Keys).Any())throw new IOException(L.T("File list mismatch.","檔案清單不符"));
   Func<Dictionary<string,byte[]>,bool> matches=b=>b.All(k=>LocalSteam.Hash(read(k.Key))==LocalSteam.Hash(k.Value));
   check();if(!matches(old))throw new IOException(L.T("Steam files changed. Restore cancelled.","Steam 版本已有變化，取消回復"));
   if(matches(desired))return;
   check();
   try{
     write(desired);
     if(!matches(desired))throw new IOException(L.T("Steam readback does not match the archive.","Steam 讀回內容與副本不一致"));
   } catch(Exception ex) {
     check();
     foreach(var key in old.Keys){
       string id=LocalSteam.Hash(read(key));
       if(id!=LocalSteam.Hash(old[key])&&id!=LocalSteam.Hash(desired[key]))throw new IOException(L.T("Concurrent changes detected. Stopped. Safety backup retained.","遊戲另有寫入，已停止。切換前的版本仍保存在封存庫。"));
     }
     write(old);
     if(!matches(old))throw new IOException(L.T("Rollback failed. Pause and keep your safety backup.","回復失敗，請保留切換前的副本並暫停遊戲。"));
     throw new IOException(L.T("Restored previous data. ","已還原切換前版本。")+ex.Message);
   }
 }
 public static void Switch(Archive db,Snapshot chosen,State expected,bool slotOnly,string seen){
   if(db.remote!=Game.Remote||db.vault!=Game.History||!Game.ReferenceBuild()||!Install.Valid(Game.Retail))throw new IOException(L.T("Unsupported build or path.","版本或路徑不符"));
   var verified=Snapshot.Load(chosen.dir,db.vault);
   if(verified.Fingerprint!=chosen.Fingerprint||verified.seed!=chosen.seed||verified.level!=chosen.level)throw new IOException(L.T("Archive has changed.","副本內容已改變"));
   if(slotOnly&&(!CanSwitch(expected,verified)||expected.verifiedAt<File.GetLastWriteTime(Path.Combine(Game.Remote,Snapshot.Slot,"index.save"))))throw new IOException(L.T("Current run and arena must be verified.","僅能在相同場次、相同關卡切換"));
   Action check=delegate{
      Game.RequireUser();int pid=Pid();
      if(slotOnly?(pid!=expected.pid||pid<=0):pid!=0)throw new IOException(L.T("Game state changed.","遊戲執行狀態已有變化"));
      if(slotOnly){
       var now=State.From(Game.Log,pid,Game.Start(pid));
       if(!CanSwitch(now,verified)||now.verifiedAt!=expected.verifiedAt)throw new IOException(L.T("Run has changed.","場次已改變"));
      }
   };
   check();
   if(!db.Ready||seen!=db.candidate||seen!=Snapshot.Read(Game.Remote).Fingerprint)throw new IOException(L.T("Save is changing.","檔案尚未穩定或已變動"));
   var previous=db.Capture(expected,"safety");
   var dst=Files(verified,slotOnly);var src=Files(previous,slotOnly);
   LocalSteam.Open();
   try{
    check();
    if(Snapshot.Read(Game.Remote).Fingerprint!=seen)throw new IOException(L.T("Files changed. Restore stopped.","版本已變動，停止回復"));
    Transaction(src,dst,LocalSteam.Read,LocalSteam.WriteChecked,check);
    foreach(var pair in dst)if(LocalSteam.Hash(File.ReadAllBytes(Path.Combine(Game.Remote,pair.Key)))!=LocalSteam.Hash(pair.Value))throw new IOException(L.T("Disk mismatch. Check Steam synchronization before playing.","磁碟版本不符，請先確認 Steam 同步。"));
   }finally{LocalSteam.Close();}
   db.Log((slotOnly?"slot19":"paired")+"\t"+Path.GetFileName(chosen.dir)+"\tprevious="+Path.GetFileName(previous.dir));
   db.last=verified.Id;db.candidate="";
 }
}
