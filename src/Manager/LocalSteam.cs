// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Linq;
using System.Diagnostics;
using System.Text;

public static partial class LocalSteam {
 const string lib="steam_api64.dll";
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path, IntPtr reserved, uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetModuleFileName(IntPtr module, StringBuilder path, uint length);
 static IntPtr api;
 static void LoadVerifiedLibrary() {
    string file=Path.Combine(Game.Retail,lib);
    if(!Game.Matches(file,Game.Api))throw new IOException(L.T("Steam library version mismatch.","Steam 程式庫版本不符。"));
    if(api==IntPtr.Zero){
       if(GetModuleHandle(lib)!=IntPtr.Zero)throw new IOException("Unexpected Steam library");
       api=LoadLibraryEx(file,IntPtr.Zero,0x00000100|0x00000800);
    }
    StringBuilder full=new StringBuilder(1024);
    if(api==IntPtr.Zero || GetModuleHandle(lib)!=api || GetModuleFileName(api,full,1024)==0 ||
       !String.Equals(full.ToString(),file,StringComparison.OrdinalIgnoreCase))throw new IOException("Steam library path mismatch");
 }
 const CallingConvention cc=CallingConvention.Cdecl;
 [DllImport(lib,CallingConvention=cc)]static extern int SteamAPI_InitFlat([Out]byte[] message);
 [DllImport(lib,CallingConvention=cc)]static extern void SteamAPI_Shutdown();
 [DllImport(lib,CallingConvention=cc)]static extern IntPtr SteamAPI_SteamRemoteStorage_v016();
 [DllImport(lib,CallingConvention=cc)]static extern IntPtr SteamAPI_SteamUser_v023();
 [DllImport(lib,CallingConvention=cc)]static extern IntPtr SteamAPI_SteamUtils_v010();
 [DllImport(lib,CallingConvention=cc)]static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr p);
 [DllImport(lib,CallingConvention=cc)]static extern uint SteamAPI_ISteamUtils_GetAppID(IntPtr p);
 [DllImport(lib,CallingConvention=cc)]static extern byte SteamAPI_ISteamRemoteStorage_FileExists(IntPtr p,string name);
 [DllImport(lib,CallingConvention=cc)]static extern int SteamAPI_ISteamRemoteStorage_GetFileSize(IntPtr p,string name);
 [DllImport(lib,CallingConvention=cc)]static extern int SteamAPI_ISteamRemoteStorage_FileRead(IntPtr p,string name,[Out]byte[] bytes,int n);
 [DllImport(lib,CallingConvention=cc)]static extern byte SteamAPI_ISteamRemoteStorage_FileWrite(IntPtr p,string name,byte[] bytes,int n);
 [DllImport(lib,CallingConvention=cc)]static extern byte SteamAPI_ISteamRemoteStorage_BeginFileWriteBatch(IntPtr p);
 [DllImport(lib,CallingConvention=cc)]static extern byte SteamAPI_ISteamRemoteStorage_EndFileWriteBatch(IntPtr p);
 static IntPtr p;
 public static void Open(){
 Game.RequireUser();LoadVerifiedLibrary();
 Environment.SetEnvironmentVariable("SteamAppId","3768760",EnvironmentVariableTarget.Process);
 Environment.SetEnvironmentVariable("SteamGameId","3768760",EnvironmentVariableTarget.Process);
 byte[] err=new byte[1024];int init=SteamAPI_InitFlat(err);if(init!=0)throw new IOException("SteamAPI_InitFlat: "+init+" "+System.Text.Encoding.UTF8.GetString(err).TrimEnd((char)0));
 try{
 var u=SteamAPI_SteamUser_v023();var v=SteamAPI_SteamUtils_v010();
 if(u==IntPtr.Zero||v==IntPtr.Zero||SteamAPI_ISteamUtils_GetAppID(v)!=3768760||(uint)SteamAPI_ISteamUser_GetSteamID(u)!=Game.Account)throw new IOException("Steam context mismatch");
 p=SteamAPI_SteamRemoteStorage_v016();if(p==IntPtr.Zero)throw new IOException("No storage interface");
 }catch{Close();throw;}
 }
 public static void Close(){p=IntPtr.Zero;SteamAPI_Shutdown();}
 public static string Hash(byte[] b){if(b==null)return "-";using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
 public static bool Exists(string f){return SteamAPI_ISteamRemoteStorage_FileExists(p,f)!=0;}
 public static byte[] Read(string f){
 if(!Exists(f))return null; int n=SteamAPI_ISteamRemoteStorage_GetFileSize(p,f);
 if(n<1||n>8388608)throw new IOException("Invalid size "+n);
 byte[] b=new byte[n];if(SteamAPI_ISteamRemoteStorage_FileRead(p,f,b,n)!=n)throw new IOException("Cannot read "+f);return b;}
}
