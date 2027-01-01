// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
class SelfTest{
 static List<string> report=new List<string>();
 static void Assert(bool ok,string label){if(!ok)throw new Exception("failed: "+label);report.Add("PASS "+label);}
 static void Reject(Action fn,string label){try{fn();}catch(IOException){Assert(true,label);return;}throw new Exception("expected rejection "+label);}
 public static void Main(){
  Game.Account=12345;
  string tmp=Path.Combine(Directory.GetCurrentDirectory(),"unit-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
  string root=Path.Combine(tmp,"sandbox"),vault=Path.Combine(tmp,"vault"),log=Path.Combine(tmp,"arena.tsv");
  int number=1;
  foreach(string n in Snapshot.Names)new Pair(new byte[]{(byte)number++,19},new byte[]{16,18}).Save(Path.Combine(root,n));
  string testLine="2090-09-17 01:02:03.004\t123\t";
  File.WriteAllLines(log,new[]{testLine+"active\t19\t141\t3",testLine+"profile\t1\t1\t42",testLine+"continue\t1\t1\t42",testLine+"kept\t1\t1\t1"});
  var state=State.From(log,123,DateTime.MinValue);
  Assert(state.has&&state.active&&state.accepted&&state.level==1&&state.seed==42&&state.lastKept=="01:02:03","valid 2/10, seed 42 and retention event");
  Assert(!State.From(log,124,DateTime.MinValue).active,"ignore other process");
  Assert(!State.From(log,123,new DateTime(2091,1,1)).active,"ignore reused process IDs");
  Assert(Game.SavePath(root,1)!=Game.SavePath(root,2),"isolate accounts");
  Reject(()=>Game.SavePath(root,0),"require an active account");
  var db=new Archive(root,vault);for(int i=0;i<3;i++)db.Tick(state);
  Assert(!db.Ready&&db.Folders().Length==0,"wait for stable file set");
  db.Tick(state);for(int i=0;i<5;i++)db.Tick(state);
  Assert(db.Folders().Length==1&&db.Ready,"one automatic archive for one stable pair");
  var snap=db.Capture(state,"manual");
  var loaded=Snapshot.Load(snap.dir,db.vault);
  Assert(snap.Fingerprint==loaded.Fingerprint,"all 8 files verified");
  Game.Account=23456;
  Reject(()=>Snapshot.Load(snap.dir,db.vault),"reject foreign account archive");
  Game.Account=12345;
  Assert(Recovery.CanSwitch(state,snap),"matching stage allowed");snap.level=2;
  Assert(!Recovery.CanSwitch(state,snap),"other stage denied");snap.level=1;snap.seed=50;
  Assert(!Recovery.CanSwitch(state,snap),"other seed denied");snap.seed=42;
  string slot=Path.Combine(root,Snapshot.Slot);
  File.WriteAllBytes(Path.Combine(slot,"index.save"),new byte[0]);
  for(int i=0;i<6;i++)db.Tick(state);
  Assert(!db.Ready&&db.Folders().Length==2,"incomplete pair ignored");
  new Pair(new byte[]{233,14,99},new byte[]{78,90}).Save(slot);
  for(int i=0;i<6;i++)db.Tick(state);
  Assert(db.Folders().Length==3&&db.last!=snap.Id,"new game does not overwrite original");
  var other=Snapshot.Read(root);
  var before=Recovery.Files(snap,true);var after=Recovery.Files(other,true);
  Assert(before.Count==2&&before.Keys.All(k=>k.StartsWith("KntSlotSaveFile-19/")),"in-game path only addresses slot 19");
  var all=Recovery.Files(other,false);
  Assert(all.Count==8&&all.Keys.All(k=>k.StartsWith("KntSlotSaveFile-19/")||k.StartsWith("KntProfileSaveFile")),"offline path limited to slot 19 and three profile pairs");
  var memory=before.ToDictionary(v=>v.Key,v=>v.Value);
  Func<string,byte[]> reader=k=>memory[k];
  bool fault=true;
  Action<Dictionary<string,byte[]>> writer=d=>{foreach(var e in d){memory[e.Key]=e.Value;if(fault){fault=false;throw new IOException("partial");}}};
  Reject(()=>Recovery.Transaction(before,after,reader,writer,delegate{}),"incomplete simulated Steam write detected");
  Assert(memory.All(k=>k.Value.SequenceEqual(before[k.Key])),"rollback after partial write");
  Recovery.Transaction(before,after,reader,writer,delegate{});
  Assert(memory.All(k=>k.Value.SequenceEqual(after[k.Key])),"in-memory readback after success");
  Reject(()=>Recovery.Transaction(before,after,reader,writer,delegate{}),"stale transaction rejected");
  File.WriteAllBytes(Path.Combine(snap.dir,Snapshot.Profile+"-BCK-1","index.save"),new byte[]{99});
  Reject(()=>Snapshot.Load(snap.dir,db.vault),"bad backup index rejected");
  File.AppendAllText(log,testLine+"unloaded\t0\t0\t0\n");
  Assert(!State.From(log,123,DateTime.MinValue).active,"detect unload");
  string src=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Payload"),retail=Path.Combine(tmp,"dummy");
  Directory.CreateDirectory(retail);Install.ChangeFiles(src,retail,false);
  Assert(Install.Valid(retail),"install and verify both files in a fake directory");
  Reject(()=>Install.ChangeFiles(src,retail,false),"never overwrite existing mod files");
  Install.ChangeFiles(src,retail,true);
  Assert(!Install.Any(retail)&&Directory.GetFiles(retail,"*.off").Length==2,"disable preserves copies");
  File.WriteAllText(Path.Combine(retail,"dinput8.dll"),"other");
  Reject(()=>Install.ChangeFiles(src,retail,false),"refuse other loaders");
  Reject(()=>Install.ChangeFiles(src,retail,true),"never disable another mod");
  File.WriteAllLines("Results.txt",report);Console.WriteLine(string.Join("\n",report.ToArray()));
 }
}
