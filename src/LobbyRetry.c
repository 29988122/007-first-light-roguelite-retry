// SPDX-License-Identifier: GPL-3.0-or-later
// Project KNT, Steam 1.4.1.0: keep the arena checkpoint. Local cr guest for
// ZKnt's DirectInputProxy. Not a replacement SDK for unrelated plugins.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <wchar.h>
#include "MinHook.h"
#ifndef LOG_FILE
// Per-user status only. Failure to create the log must never affect game I/O.
static wchar_t logPath[MAX_PATH];
static const wchar_t *eventPath(void) {
    if (logPath[0]) return logPath;
    wchar_t path[MAX_PATH];
    DWORD n=GetEnvironmentVariableW(L"LOCALAPPDATA",path,MAX_PATH);
    if (!n || n>=MAX_PATH-32) return L"";
    wcscat(path,L"\\LobbyRetry");
    if (!CreateDirectoryW(path,NULL) && GetLastError()!=ERROR_ALREADY_EXISTS) return L"";
    DWORD attrs=GetFileAttributesW(path);
    if (attrs==INVALID_FILE_ATTRIBUTES || !(attrs&FILE_ATTRIBUTE_DIRECTORY)
        || (attrs&FILE_ATTRIBUTE_REPARSE_POINT)) return L"";
    wcscat(path,L"\\arena.tsv");
    DWORD a=GetFileAttributesW(path);
    if (a!=INVALID_FILE_ATTRIBUTES && (a&FILE_ATTRIBUTE_REPARSE_POINT)) return L"";
    wcscpy(logPath,path);
    return logPath;
}
#else
static const wchar_t *eventPath(void) { return LOG_FILE; }
#endif
#define SLOT 19
#define MANAGER 0x657b280
#define MODEL 0x657bba8
#define GAME_CHECK 0x15f1120
#define GAME_SLOT 0x15f1370
#define ARENA_INFO 0x15cbfd0
#define ARENA_DROP 0x15ccf50
static unsigned char *game;
static volatile LONG ready;
static void trace(const char *op, int value, int detail, int reason) {
    DWORD error=GetLastError();
    SYSTEMTIME t; GetLocalTime(&t);
    char buf[256];
    int n=snprintf(buf,sizeof(buf),"%04d-%02d-%02d %02d:%02d:%02d.%03d\t%lu\t%s\t%d\t%d\t%d\r\n",
      t.wYear,t.wMonth,t.wDay,t.wHour,t.wMinute,t.wSecond,t.wMilliseconds,
      (unsigned long)GetCurrentProcessId(),op,value,detail,reason);
    if (n>0 && n<(int)sizeof(buf)) {
        HANDLE f=CreateFileW(eventPath(),FILE_APPEND_DATA,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,
            NULL,OPEN_ALWAYS,FILE_ATTRIBUTE_NORMAL|FILE_FLAG_OPEN_REPARSE_POINT,NULL);
        if (f!=INVALID_HANDLE_VALUE) {DWORD sent;WriteFile(f,buf,n,&sent,NULL); CloseHandle(f);}
    }
    SetLastError(error);
}

// Metadata may change on a repack. Check the mapped locations we use.
static int mapped(uint32_t rva,size_t n,int code) {
    MEMORY_BASIC_INFORMATION info;
    uintptr_t addr=(uintptr_t)game+rva;
    if(!VirtualQuery((void*)addr,&info,sizeof(info)) || info.AllocationBase!=game ||
       info.State!=MEM_COMMIT || (info.Protect&(PAGE_GUARD|PAGE_NOACCESS)))return 0;
    if(code && !(info.Protect&(PAGE_EXECUTE_READ|PAGE_EXECUTE_READWRITE|PAGE_EXECUTE_WRITECOPY)))return 0;
    return n<=info.RegionSize-(addr-(uintptr_t)info.BaseAddress);
}
static int same(uint32_t rva, const char *seq, size_t n) {
    return mapped(rva,n,1) && !memcmp(game+rva,seq,n);
}
static int supported(void) {
    if (!game || GetModuleHandleW(L"007FirstLight.exe")!=(HMODULE)game) return 0;
    if (!mapped(MANAGER,sizeof(void*),0) || !mapped(MODEL,sizeof(void*),0))return 0;
    return same(ARENA_DROP,"\x40\x53\x48\x83\xec\x40\x48\x8b\xd9\xb2\x13\x48\x81\xc1\x28\x09",16) &&
           same(ARENA_DROP+18,"\xe8\xb9\x41\x02\x00\x84\xc0\x74\x2f",9) &&
           same(ARENA_DROP+49,"\xb2\x13\x48\x8b\xcb",5) &&
           same(ARENA_DROP+69,"\xe8\x66\xea\xff\xff\x48\x83\xc4\x40\x5b\xc3",11) &&
           same(0x13f349c,"\xe8\xaf\x9a\x1d\x00\x48\x8b\xcf\xe8\xd7\x30\x1e\x00",13) &&
           same(0x15d5641,"\xe8\x0a\x79\xff\xff\x48\x8b\xcf",8) &&
           same(0x15d57c5,"\xe8\x86\x77\xff\xff\x48\x8b\xcb",8) &&
           same(GAME_CHECK,"\x48\x89\x5c\x24\x08\x48\x89\x6c\x24\x10\x48\x89\x74\x24\x18\x57",16) &&
           same(GAME_SLOT,"\x48\x89\x5c\x24\x18\x55\x56\x57\x41\x54\x41\x57\x48\x83\xec\x20",16) &&
           same(ARENA_INFO,"\x4c\x89\x44\x24\x18\x53\x48\x83\xec\x50\x80\xfa\x13\x0f\x85\x7b",16);
}

typedef struct {int32_t seed,mission; void **begin, **end; uint64_t capacity;} ArenaInfo;
typedef unsigned char (*CheckFn)(void*,unsigned char);
typedef unsigned char (*InfoFn)(void*,unsigned char,ArenaInfo*);
typedef void (*DropFn)(void*);
static CheckFn realCheck;
static InfoFn realInfo;
static DropFn realDrop;
static volatile LONG lastPresent=-1,lastMission=-2,lastSeed=0;
static volatile LONG64 nextCheck;
static volatile LONG busy;

// Only read existing value fields. No game allocation, serialization, or
// profile writes in this observer. ZDynamicObject = type / value.
typedef struct {void *type; void *value;} Value;
typedef struct {uint32_t size,unused; const char *name; Value v;} Member;
typedef struct {Member *first,*last;} Members;
static Value *member(Value *object,const char *name) {
    if (!object || object->type!=game+0x6887bd8 || !object->value) return NULL;
    Members *m=object->value;
    if(!m->first || (uintptr_t)m->last<(uintptr_t)m->first ||
       (uintptr_t)m->last-(uintptr_t)m->first>256*sizeof(Member)) return NULL;
    size_t len=strlen(name);
    for(Member *p=m->first;p<m->last;++p)
        if(p->name && (p->size&0x3fffffff)==len && !memcmp(p->name,name,len)) return &p->v;
    return NULL;
}
static int number(const Value *v,int missing) {
    if(!v || !v->value) return missing;
    if(v->type==game+0x360a828) return (int)*(const double*)v->value;
    if(v->type==game+0x350b3d8) return *(const int*)v->value;
    return missing;
}
typedef Value* (*EntryFn)(void*,unsigned char);
static EntryFn entry;
static void noteEntry(void *profile,int present,int force) {
    int level=-1,seed=0;
    if(present) {
        Value *slot=entry(profile,SLOT);
        Value *arena=member(slot,"ArenaRun");
        level=number(member(arena,"MissionIndex"),-1);
        seed=number(member(arena,"Seed"),0);
    }
    if(force || present!=lastPresent || level!=lastMission || seed!=lastSeed) {
        lastPresent=present;lastMission=level;lastSeed=seed;
        trace("profile",present,level,seed);
    }
}
static unsigned char checkSlot(void *model,unsigned char slot) {
    unsigned char result=realCheck(model,slot);
    if(model!=game+MODEL || !ready) return result;
    LONG64 now=(LONG64)GetTickCount64();
    if(now<nextCheck || InterlockedCompareExchange(&busy,1,0))return result;
    nextCheck=now+750;
    unsigned char present=(slot==SLOT ? result : realCheck(model,SLOT));
    noteEntry(model,present,0);
    InterlockedExchange(&busy,0);
    return result;
}
static unsigned char readArena(void *manager,unsigned char slot,ArenaInfo *out) {
    unsigned char value=realInfo(manager,slot,out);
    if(manager==game+MANAGER && slot==SLOT) {
        int mission=(value && out)?out->mission:-1, seed=(value && out)?out->seed:0;
        static volatile LONG prior=-2,priorSeed=0;
        if(mission!=prior || seed!=priorSeed) {
            prior=mission;priorSeed=seed;
            trace("continue",value,mission,seed);
        }
    }
    return value;
}

// The only gameplay rule changed. This void helper has no argument for
// other slots, no callback and no scene transition. Its three callers
// perform normal game teardown / next run setup after returning.
static void onDrop(void *manager, uintptr_t caller) {
    if(!ready || manager!=game+MANAGER) {realDrop(manager);return;}
    int event=caller==0x13f34a1?1:caller==0x15d57ca?2:caller==0x15d5646?3:0;
    if (!event) { trace("unknown-caller",0,0,0);realDrop(manager);return; }
    void *profile=game+MODEL;
    unsigned char present=realCheck(profile,SLOT);
    noteEntry(profile,present,1);
    trace("kept",present,lastMission,event);
}
static void keepArena(void *manager) {
    onDrop(manager, (uintptr_t)__builtin_return_address(0)-(uintptr_t)game);
}
static int add(uint32_t offset,void *replacement,void **original) {
    MH_STATUS s=MH_CreateHook(game+offset,replacement,original);
    if(s==MH_OK)s=MH_QueueEnableHook(game+offset);
    if(s!=MH_OK)trace("registration-failed",s,(int)offset,0);
    return s==MH_OK;
}
static void stop(void) {
    ready=0;
    MH_Uninitialize();
    trace("unloaded",0,0,0);
}
// cr.h ABI used by the unmodified DirectInputProxy from ZKntSDK.
__declspec(dllexport) int cr_main(void *ctx,int op) {
    (void)ctx;
    if(op==2 || op==3) {if(ready)stop();return 0;}
    if(op!=0 || ready)return 0;
    (void)eventPath();
    game=(unsigned char*)GetModuleHandleW(NULL);
    if(!supported()){trace("unsupported",0,0,0);return 0;}
    entry=(EntryFn)(game+GAME_SLOT);
    MH_STATUS status=MH_Initialize();
    if(status!=MH_OK){trace("init-failed",status,0,0);return 0;}
    if(!add(ARENA_DROP,keepArena,(void**)&realDrop) ||
       !add(GAME_CHECK,checkSlot,(void**)&realCheck) ||
       !add(ARENA_INFO,readArena,(void**)&realInfo)) {
        stop();return 0;
    }
    ready=1;
    status=MH_ApplyQueued();
    if(status!=MH_OK){trace("activation-failed",status,0,0);stop();return 0;}
    trace("active",19,141,3);
    return 0;
}
