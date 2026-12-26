using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using FluxDeck;
class Test {
    static int checks;
    static void Check(bool valid,string desc) { if(!valid) throw new Exception(desc); checks++; }
    [STAThread] static void Main() {
        var app = new Application();
        using (var c=new Chaos(null)) {
            var t=typeof(Chaos);
            const BindingFlags stat = BindingFlags.Static|BindingFlags.NonPublic;
            const BindingFlags inst = BindingFlags.Instance|BindingFlags.NonPublic;
            for(int i=0;i<20;i++) {
                var keys=c.Tiles();
                Check(keys.Length==11,"tile count");
                int target=Array.FindIndex(keys,key=>key.Label=="Forbidden");
                Check(target>=6 && target<=10,"moving target");
                foreach(var k in keys) Check(k.Color>=0 && k.Color<8 && Art.Paths.ContainsKey(k.Icon) && k.Label.Length<=14,"valid");
                c.Press(target);
                Check(c.Tiles()[target].Label=="","dodge");
                Check(c.Press(target)=="Missed me.","empty spot");
            }
            Check(c.Press(1).Contains("No games"),"no allowlist");
            t.GetField("step",inst).SetValue(c,1);
            Check(c.Tiles()[7].Label=="2. Unlock","arm 1");
            t.GetField("step",inst).SetValue(c,2);
            Check(c.Tiles()[9].Label=="3. Confirm","arm 2");
            c.Tick(0);
            Check(c.Tiles()[1].Label=="Rage quit","expiry");
            c.Tick(300);
            Check((int)t.GetField("active",inst).GetValue(c)==0,"reset");
            int knocks=0;
            c.Knock=delegate{knocks++;};
            c.Press(5);
            Check(knocks==1 && Array.TrueForAll(c.Tiles(),k=>k.Color==4),"mock flash");
            c.Leave();
            Check(c.Tiles()[0].Color==5,"reset flash");
            Check((string)t.GetMethod("Money",stat).Invoke(null,new object[]{5})=="£1.25","currency");
            var w=(Window)t.GetMethod("MakeSheet",stat).Invoke(null,null);
            w.Measure(new Size(1600,900)); w.Arrange(new Rect(0,0,1600,900)); w.UpdateLayout();
            var tab=(DataGrid)w.FindName("Sheet");
            var total=(TextBlock)w.FindName("Summary");
            string old=total.Text;
            var row=(Chaos.BudgetRow)tab.Items[0];
            long v=row.Variance;
            row.Oct+=100;
            Check(row.Variance==v-100 && total.Text!=old,"recalculation");
            Check(tab.Items.Count==96 && tab.Columns.Count==10,"dimensions");
            w.Close();
        }
        Console.WriteLine("{0} assertions passed.",checks);
    }
}
