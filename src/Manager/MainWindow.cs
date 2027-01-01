// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed class ActionControl : Button {
    protected override void OnPaint(PaintEventArgs e){
        if(Enabled){base.OnPaint(e);return;}
        e.Graphics.Clear(BackColor);
        ControlPaint.DrawBorder(e.Graphics,ClientRectangle,Color.FromArgb(53,73,86),ButtonBorderStyle.Solid);
        TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Color.FromArgb(153,172,189),
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
    }
}

sealed partial class MainWindow : Form {
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    static readonly Color mint=Color.FromArgb(120,237,204), muted=Color.FromArgb(187,201,216),
        amber=Color.FromArgb(255,206,134), ink=Color.FromArgb(16,26,38), tile=Color.FromArgb(27,44,60);
    const string NameOfApp="Roguelite Retry";
    readonly Label status,guide,summary,footer,hotkey,warning;
    readonly Button setup,play,copy,restore;
    readonly ListBox list=new ListBox();
    readonly List<Snapshot> items=new List<Snapshot>();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
    readonly EventWaitHandle wake;
    readonly Archive db;
    bool registered,leaving,installed,compatible,conflict,healthy;
    DateTime next,started;
    int pid=-1,invalid;
    State session=new State();
    string stamp="";
    static string T(string en,string zh){return L.T(en,zh);}

    Label Line(int x,int y,int w,int h,string text,Color c,float size,bool bold) {
        var label=new Label {Text=text, ForeColor=c,Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular),
            AutoEllipsis=true,UseMnemonic=false};
        label.SetBounds(x,y,w,h);Controls.Add(label);return label;
    }
    Button ActionButton(int x,int y,int w,string text,Action action) {
        var button=new ActionControl {Text=text,FlatStyle=FlatStyle.Flat,ForeColor=mint,BackColor=tile,Cursor=Cursors.Hand};
        button.SetBounds(x,y,w,40);
        button.FlatAppearance.BorderColor=Color.FromArgb(64,102,113);
        button.FlatAppearance.MouseOverBackColor=Color.FromArgb(39,74,87);
        button.Click+=delegate{try{action();}catch(Exception e){Error(e.Message);}};
        Controls.Add(button);return button;
    }
    public MainWindow(EventWaitHandle signal,bool preview) {
        wake=signal;
        Text=NameOfApp+"  |  "+T("Double or Die","拼死一搏");
        Font=new Font(L.Chinese?"Microsoft JhengHei UI":"Segoe UI",10);
        AutoScaleDimensions=new SizeF(96F,96F);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(760,534);FormBorderStyle=FormBorderStyle.FixedSingle;
        BackColor=ink;ForeColor=Color.White;StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        Line(24,18,462,37,NameOfApp,Color.White,19,true);
        hotkey=Line(486,26,248,28,"F8",muted,10,true);hotkey.TextAlign=ContentAlignment.TopRight;
        Line(25,63,705,21,T("DOUBLE OR DIE     /     STEAM   1.4.1.0","拼死一搏     /     STEAM   1.4.1.0"),mint,9,true);
        status=Line(23,88,716,37,T("Checking installation…","正在檢查安裝…"),Color.White,14,true);
        guide=Line(25,127,709,53,"",muted,10,false);
        summary=Line(25,186,708,26,"",amber,10,true);
        list.SetBounds(25,216,710,135);list.IntegralHeight=false;list.BorderStyle=BorderStyle.FixedSingle;
        list.Font=new Font(Font.FontFamily,10.5f);list.ItemHeight=24;list.DrawMode=DrawMode.OwnerDrawFixed;
        list.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
            if(e.Index<0)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var brush=new SolidBrush(selected?Color.FromArgb(34,83,91):tile))e.Graphics.FillRectangle(brush,e.Bounds);
            var rect=e.Bounds;rect.X+=10;rect.Width-=14;
            TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,rect,selected?mint:Color.White,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        };
        list.BackColor=tile;list.ForeColor=Color.White;list.SelectedIndexChanged+=delegate{Buttons();};Controls.Add(list);
        footer=Line(25,363,710,56,"",muted,10,false);
        setup=ActionButton(25,425,130,T("Install","安裝保護"),ToggleInstall);
        copy=ActionButton(165,425,134,T("Back up now","另存目前進度"),CopyNow);
        restore=ActionButton(309,425,154,T("Restore","還原"),RestoreNow);
        ActionButton(473,425,100,T("Refresh","重新整理"),delegate{Poll(true);RefreshList();});
        play=ActionButton(583,425,152,T("Play + F8","啟動遊戲與 F8"),PlayOrHide);
        warning=Line(25,480,710,48,T("Unofficial. IOI's EULA requires written permission for mods. Back up your saves first.\nClose to tray. Use the tray menu to quit the manager.","非官方模組。IOI 條款要求事先取得書面許可，請先備份存檔。\n關閉視窗會縮到系統匣，從系統匣選單可結束管理器。"),muted,9,false);
        if(preview)return;
        db=new Archive(Game.Remote,Game.History);
        tray.Icon=SystemIcons.Application;tray.Text=NameOfApp+"  /  F8";tray.Visible=true;
        tray.DoubleClick+=delegate{Reveal();};
        var menu=new ContextMenuStrip();
        menu.Items.Add(T("Show manager","開啟管理器"),null,delegate{Reveal();});
        menu.Items.Add(T("Quit manager","結束管理器"),null,delegate{leaving=true;Application.ExitThread();});
        tray.ContextMenuStrip=menu;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(!leaving && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
        };
        tick.Interval=750;
        tick.Tick+=delegate{if(wake.WaitOne(0))Reveal();else Poll(false);};
        tick.Start();
    }
    bool Confirm(string message){
        return MessageBox.Show(this,message,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void Error(string message){MessageBox.Show(this,message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void ToggleInstall(){
        Poll(true);if(!setup.Enabled)return;
        bool disable=installed;
        string message=disable?T("Rename the two verified DLLs to .off? Your saves and backups will remain in place.","將兩個已驗證的 DLL 改名為 .off？現有存檔與封存都會保留。"):
            T("IOI requires express written permission to use mods. Back up your Steam saves first. Install the two DLLs for this Windows game installation?",
              "IOI 要求使用模組須取得書面許可。請先備份 Steam 存檔。要為這份遊戲安裝兩個 DLL 嗎？");
        if(!Confirm(message+"\n\n"+Game.Retail+"\n\nZKntSdk.dll   +   dinput8.dll"))return;
        try{Install.Apply(disable);}finally{Poll(true);RefreshList();}
    }
    void PlayOrHide(){
        Poll(true);
        if(pid==0){
            if(!installed||!compatible||!healthy)return;
            Process.Start(new ProcessStartInfo("steam://rungameid/"+Game.App){UseShellExecute=true});
        }
        Hide();
    }
    void Reveal(){
        Poll(true);RefreshList();TopMost=pid>0;Show();if(!IsWindowVisible(Handle)){Hide();Show();}
        Activate();BringToFront();
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312&&m.WParam.ToInt32()==81){if(Visible)Hide();else Reveal();return;}
        base.WndProc(ref m);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(k==Keys.Escape||(!registered&&k==Keys.F8)){Hide();return true;}
        return base.ProcessCmdKey(ref m,k);
    }
    void Bind(bool on){
        if(on&&!registered)registered=RegisterHotKey(Handle,81,0x4000,0x77);
        if(!on&&registered){UnregisterHotKey(Handle,81);registered=false;}
        hotkey.Text=registered?T("F8    /    Show or hide","F8    /    顯示或隱藏"):
            on?T("F8 busy · Use tray icon","F8 已占用 · 使用系統匣"):T("F8    /    In game","F8    /    遊戲中使用");
    }
    static string FileStamp(string path){
        var file=new FileInfo(path);
        return file.Exists ? file.Length+"@"+file.LastWriteTimeUtc.Ticks:"missing";
    }
    void Poll(bool force){
        try{
            if(force||DateTime.UtcNow>=next){
                Game.RequireUser();
                int now=Game.Pid();
                if(now<0)throw new IOException(T("Unexpected game process. Manager paused.","遊戲程序不符，暫停管理器。"));
                DateTime start=Game.Start(now);
                string key=FileStamp(Game.Exe)+"/"+String.Join("/",Install.Names.Select(n=>FileStamp(Path.Combine(Game.Retail,n))));
                if(force||key!=stamp||started!=start){
                    compatible=Game.Compatible();installed=Install.Valid(Game.Retail);
                    conflict=!installed&&Install.Any(Game.Retail);stamp=key;
                }
                pid=now;started=start;Bind(pid>0);next=DateTime.UtcNow.AddSeconds(3);
            }
            healthy=true;
            session=installed&&compatible?State.From(Game.Log,pid,started):new State{pid=pid};
            bool changed=installed&&compatible&&db.Tick(session);
            if(TopMost!=(pid>0 && Visible))TopMost=pid>0 && Visible;
            if(changed&&Visible)RefreshList();
            status.Text=!compatible?T("Build mismatch · Protection unavailable","版本不符 · 無法提供保護"):
                conflict?T("Another mod or a partial install was found","偵測到其他模組或安裝不完整"):
                !installed?T("Ready to install","可以安裝"):pid==0?T("Installed · Launch from Steam or Play + F8","已安裝 · 可從 Steam 或本視窗啟動"):session.Summary;
            status.ForeColor=(!compatible||conflict||(pid>0&&!session.active))?amber:mint;
            guide.Text=!compatible?T("Do not rely on the checkpoint until a compatible build is available.","適用的新版推出前，請勿依賴此保護。"):
                conflict?T("No files were overwritten. Check Retail for dinput8.dll or ZKntSdk.dll. The full SDK uses the same filenames.","沒有覆蓋任何檔案。請檢查 Retail 裡的 dinput8.dll 與 ZKntSdk.dll。完整版 SDK 也會用到同名檔案。"):
                !installed?T("Close the game and select Install. The core loads on game launch. Keep this app open for F8 and local archives.","關閉遊戲後選「安裝保護」。保護隨遊戲載入。F8 與自動封存需要管理器保持開啟。"):
                T("Pause → Exit to TacSim → Double or Die → Continue Run.\nEnter the simulation to retry from the lounge. The original loss warning still appears.","暫停 → 退出至戰術模擬系統 → 拼死一搏 → 繼續場次。\n走進入口可重試同一關。遊戲原有的進度遺失警告仍會顯示。");
            summary.Text=T("Local archives","本機封存")+(installed&&compatible?"    /    "+db.status:"")+
                (session.lastKept==""?"":T("    /    Last kept ","    /    上次保留 ")+session.lastKept)+
                (invalid>0?T("    /    Rejected ","    /    驗證失敗 ")+invalid:"");
            Buttons();
        }catch(Exception e){
            healthy=false;status.Text=T("Manager paused","管理器暫停");status.ForeColor=amber;
            guide.Text=e.Message;footer.Text="";summary.Text="";Bind(false);
            setup.Enabled=copy.Enabled=restore.Enabled=play.Enabled=false;
            next=DateTime.MinValue;
        }
    }
    Snapshot Selected(){return list.SelectedIndex>=0&&list.SelectedIndex<items.Count?items[list.SelectedIndex]:null;}
    bool Fresh(){
        return session.has&&session.verifiedAt>=File.GetLastWriteTime(Path.Combine(Game.Remote,Snapshot.Slot,"index.save"));
    }
    void Buttons(){
        if(db==null||!healthy)return;
        var pick=Selected();bool live=pick!=null&&Recovery.CanSwitch(session,pick)&&Fresh();
        bool same=pick!=null&&pick.Id==db.last;
        setup.Text=installed?T("Disable","停用保護"):T("Install","安裝保護");
        setup.Enabled=pid==0&&(installed||(!conflict&&compatible));
        copy.Enabled=installed&&compatible&&db.Ready;
        restore.Enabled=copy.Enabled&&pick!=null&&(pid==0?pick.Fingerprint!=db.candidate:!same&&live);
        restore.Text=pid==0?T("Restore set","回復配對存檔"):T("Switch copy","切換同關副本");
        play.Enabled=pid>0||installed&&compatible;
        play.Text=pid>0?T("Hide","隱藏"):T("Play + F8","啟動遊戲與 F8");
        footer.Text=pick==null?T("Backups appear after the slot, profile and both rotating backups have finished saving.","等第 19 槽、玩家主檔和兩份輪替備份都寫入完成後，這裡就會顯示封存。"):
            pid==0?T("Restoring an archive also restores three profile files. Other progress may roll back. Wait for Steam Cloud to finish before restoring.","配對還原會同時更新三份玩家資料，其他進度可能回溯。請先等 Steam 雲端同步完成。"):
            same?T("Current checkpoint. Use Continue Run to retry. Start Run creates a new run.","這是目前的存檔。重試請選「繼續場次」，「開始場次」會另開新局。"):
            live?T("Switch only from the TacSim hub with the briefing closed. Wait until saving finishes.","僅限在戰術模擬大廳、簡報已關閉且存檔寫完時，切換相同場次及關卡的副本。"):
            T("To restore another run, close the game, let Steam finish syncing and select Restore set.","跨場次或關卡未確認時，請關閉遊戲，等待 Steam 同步完成再選「回復配對存檔」。");
    }
    void RefreshList(){
        string previous=Selected()==null?"":Selected().dir;
        invalid=0;items.Clear();list.BeginUpdate();list.Items.Clear();
        try{
            foreach(string folder in db.Folders()){
                try{var s=Snapshot.Load(folder,db.vault);items.Add(s);list.Items.Add(s.Display(db.last));}
                catch(IOException){invalid++;}catch(UnauthorizedAccessException){invalid++;}
            }
            if(items.Count>0)list.SelectedIndex=Math.Max(0,items.FindIndex(s=>s.dir==previous));
        }finally{list.EndUpdate();}
        Buttons();
    }
    void CopyNow(){
        Poll(true);if(!copy.Enabled)return;
        db.Capture(session,"manual");RefreshList();list.SelectedIndex=0;
    }
    void RestoreNow(){
        var s=Selected();Poll(true);
        if(s==null||!restore.Enabled||Selected()==null||s.dir!=Selected().dir)return;
        var prior=session;string expected=db.candidate;bool live=pid>0;
        string message=live?T("Switch slot 19 only? Confirm you are in the TacSim hub with the briefing closed and no active mission.",
            "僅切換第 19 槽。請確認已回到戰術模擬大廳，簡報已關閉且沒有進行中的任務。"):
            T("Restore slot 19 and all three player profile files? Progress elsewhere may roll back.",
            "要回復第 19 槽和三份玩家資料嗎？其他進度可能隨之回溯。");
        message+="\n\n"+s.Display(db.last)+"\n\n"+T("The manager will back up the current set first. Steam Cloud may sync this change. Continue?",
            "將先保留現況，Steam 雲端可能同步這次變更。確定繼續嗎？");
        if(!Confirm(message))return;
        tick.Stop();
        try{Recovery.Switch(db,s,prior,live,expected);
            MessageBox.Show(this,live?T("Reopen the briefing and select Continue Run.","請重新開啟簡報，選「繼續場次」。"):
                T("Files verified. Let Steam finish syncing before you play.","已讀回驗證。請先等 Steam 完成同步再開遊戲。"),Text);}
        finally{tick.Start();Poll(true);RefreshList();}
    }
    public void Run(){
        Reveal();Application.Run();
    }
    public void Finish(){
        tick.Stop();Bind(false);tray.Visible=false;tray.Dispose();tick.Dispose();
    }
    [STAThread] public static int Main(string[] args){
        if(args.Contains("--en"))L.Chinese=false;
        if(args.Contains("--zh-TW"))L.Chinese=true;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            bool first;
            using(var mutex=new Mutex(true,@"Local\RogueliteRetryApp3",out first))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\RogueliteRetryShow3")){
                if(!first){signal.Set();return 0;}
                Game.Discover();
                using(var app=new MainWindow(signal,false)){try{app.Run();}finally{app.Finish();}}
            }
            return 0;
        }catch(Exception e){MessageBox.Show(e.Message,NameOfApp,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
