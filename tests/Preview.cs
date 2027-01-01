// SPDX-License-Identifier: GPL-3.0-or-later
// Offline UI preview. Synthetic entries only. No hotkey registration or file discovery.
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
sealed partial class MainWindow {
    public void Render(string output){
        status.Text=new State{active=true,has=true,level=1}.Summary;status.ForeColor=mint;
        guide.Text=T("Pause → Exit to TacSim → Double or Die → Continue Run.\nEnter the simulation to retry from the lounge. The original loss warning still appears.","暫停 → 退出至戰術模擬系統 → 拼死一搏 → 繼續場次。\n走進入口可重試同一關。遊戲原有的進度遺失警告仍會顯示。");
        hotkey.Text=T("F8    /    Show or hide","F8    /    顯示或隱藏");
        summary.Text=T("Local archives    /    Archived    /    Last kept 17:40:12","本機封存    /    目前已封存    /    上次保留 17:40:12");
        list.Items.Add(T("05/01 17:42:11    Arena 2    Automatic    A012B345    Current","05/01 17:42:11    第 2 關    自動備份    A012B345    目前"));
        list.Items.Add(T("05/01 17:31:08    Arena 2    Manual    23CD0900","05/01 17:31:08    第 2 關    手動備份    23CD0900"));
        list.Items.Add(T("05/01 17:05:32    Arena 1    Automatic    E01F0000","05/01 17:05:32    第 1 關    自動備份    E01F0000"));
        list.SelectedIndex=0;
        footer.Text=T("Current checkpoint. Use Continue Run to retry. Start Run creates a new run.","這是目前的存檔。重試請選「繼續場次」，「開始場次」會另開新局。");
        setup.Text=T("Disable","停用保護");setup.Enabled=false;
        restore.Text=T("Switch copy","切換同關副本");restore.Enabled=false;play.Text=T("Hide","隱藏");
        using(var panel=new Panel{Size=ClientSize,Font=Font,BackColor=BackColor,ForeColor=ForeColor}){
            while(Controls.Count>0)panel.Controls.Add(Controls[0]);
            panel.CreateControl();
            using(var bitmap=new Bitmap(panel.Width,panel.Height)){
                panel.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                bitmap.Save(output,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
class Preview {
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        foreach(bool zh in new[]{false,true}){
            L.Chinese=zh;
            using(var app=new MainWindow(null,true))app.Render(zh?"manager-zh-TW.png":"manager-en.png");
        }
    }
}
