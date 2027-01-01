// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;

sealed class Pair {
 public byte[] data,index;
 public string id;
 static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
 public Pair(byte[] a,byte[] b){
 if(a.Length<1||b.Length<1)throw new IOException(L.T("Empty file","空白檔案"));
 data=a;index=b;id=Hash(a)+"-"+Hash(b);
 }
 public void Save(string dir){
 Directory.CreateDirectory(dir);
 File.WriteAllBytes(Path.Combine(dir,"data.save"),data);
 File.WriteAllBytes(Path.Combine(dir,"index.save"),index);
 }
 static byte[] ReadShared(string file){
 if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException(L.T("Skipping linked file","略過重新導向的檔案"));
 using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
 using(var ms=new MemoryStream()){if(f.Length<1||f.Length>8388608)throw new IOException(L.T("Invalid file size","檔案大小異常"));long size=f.Length; f.CopyTo(ms);if(ms.Length!=size)throw new IOException("File changed");return ms.ToArray();}}
 public static Pair Read(string dir){
 if(Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked directory");
 string a=Path.Combine(dir,"data.save"),b=Path.Combine(dir,"index.save");
 if(!File.Exists(a)&&!File.Exists(b)){
 if(Directory.Exists(dir)){Directory.GetFiles(dir);if(Directory.GetFileSystemEntries(dir).Length!=0)throw new IOException(L.T("Unexpected slot contents","槽位含額外檔案"));}
 return null;}
 if(!File.Exists(a)||!File.Exists(b))throw new IOException(L.T("Waiting for matching files","等待檔案成對"));
 return new Pair(ReadShared(a),ReadShared(b));
 }
 public static string Id(Pair p){return p==null?"empty":p.id;}
}
