// SPDX-License-Identifier: GPL-3.0-or-later
#define LOG_FILE L"RuleTest.tsv"
#include "../src/LobbyRetry.c"
#include <assert.h>
static int removed,infoCalls,slotReads;
static Value simulated;
static unsigned char present;
static unsigned char testCheck(void *model,unsigned char n) {
    (void)model; return n==19?present:n==20;
}
static Value *testEntry(void *model,unsigned char n) {
    assert(n==19 && model==game+MODEL);++slotReads;return &simulated;
}
static unsigned char testInfo(void *manager,unsigned char n,ArenaInfo *out) {
    ++infoCalls; if(manager!=game+MANAGER || n!=19 || !present)return 0;
    out->seed=123;out->mission=1;return 1;
}
static void testDrop(void *manager){(void)manager;++removed;}
int main(void) {
    game=calloc(1,0x6e8a000);assert(game);
    realCheck=testCheck; realDrop=testDrop; realInfo=testInfo; entry=testEntry;
    void *manager=game+MANAGER; void *model=game+MODEL;
    double seed=123, level=1;
    Member fields[]={{4,0,"Seed",{game+0x360a828,&seed}},{12,0,"MissionIndex",{game+0x360a828,&level}}};
    Members arena={fields,fields+2};
    Member row={8,0,"ArenaRun",{game+0x6887bd8,&arena}};
    Members fields2={&row,&row+1};
    simulated=(Value){game+0x6887bd8,&fields2};
    onDrop(manager,0x13f34a1);assert(removed==1);
    ready=1;
    assert(!checkSlot(model,19)); assert(!slotReads);
    onDrop(manager,0x13f34a1);assert(!slotReads && removed==1);
    present=1;nextCheck=0;assert(checkSlot(model,19)); assert(lastMission==1);
    const uintptr_t cases[]={0x13f34a1,0x15d57ca,0x15d5646};
    for(int i=0;i<100;i++)onDrop(manager,cases[i%3]);
    assert(removed==1 && lastMission==1);
    onDrop(model,cases[0]); assert(removed==2);
    onDrop(manager,0x20000); assert(removed==3);
    for(int n=0;n<32;n++)assert(checkSlot(model,n)==testCheck(model,n));
    ArenaInfo output={0}; assert(readArena(manager,19,&output)==1);
    assert(output.seed==123 && output.mission==1 && !readArena(manager,20,&output));
    present=0;assert(!readArena(manager,19,&output));assert(infoCalls==3);
    present=1;level=9; onDrop(manager,cases[1]); assert(lastMission==9 && removed==3);
    simulated.type=NULL;onDrop(manager,cases[2]); assert(lastMission==-1);
    free(game); puts("PASS: dormant and unrelated managers unchanged, missing slot not manufactured, 100 retries, same menu data, 32 slot checks, last mission, unsupported metadata.");
    return 0;
}
