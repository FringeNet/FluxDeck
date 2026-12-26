using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using FluxDeck;

class Check
{
    static int checks;
    static void CheckIt(bool ok,string note) { if(!ok) throw new Exception(note); ++checks; }
    [STAThread] static void Main()
    {
        var app = new Application();
        using (var a = new Assist()) {
            CheckIt(!a.Listening,"initial listening");
            a.Up(0); a.CancelVoice(); a.Down(-1); a.Down(5); a.Up(2);
            CheckIt(!a.Listening && a.Advice=="Ready","spurious input");
            Type t = typeof(Assist);
            const BindingFlags flags = BindingFlags.NonPublic|BindingFlags.Static;
            var screen = t.GetMethod("Sensitive",flags);
            foreach(string title in new[]{"Bitwarden", "My Passwords", "Online Banking", "Sign in","InPrivate Tab", ".env - Visual Studio","Checkout",""})
                CheckIt((bool)screen.Invoke(null,new object[]{"test",title}),"sensitive title");
            CheckIt(!(bool)screen.Invoke(null,new object[]{"test","Code.cs"}),"ordinary title");

            // Parse the review UI only. Its live constructor would discover installed apps.
            Type td = t.GetNestedType("Dialog",BindingFlags.NonPublic);
            string markup=(string)td.GetField("Markup",flags).GetRawConstantValue();
            Window w=(Window)XamlReader.Parse(markup);
            foreach(string name in new[]{"Input","GoBtn","CloseBtn","CopyBtn","Remove","Zoom","Shot","Preview","Privacy"})
                CheckIt(w.FindName(name)!=null,"Review control "+name);
            var edit=(TextBox)w.FindName("Input");
            CheckIt(edit.AcceptsReturn && edit.MaxLength>0,"Draft editor");
            CheckIt(!((Button)w.FindName("GoBtn")).IsDefault,"Enter must not submit implicitly");
            CheckIt(((Image)w.FindName("Shot")).Source==null,"No initial capture");
            w.Measure(new Size(650,600)); w.Arrange(new Rect(0,0,650,600));
            CheckIt(!w.IsVisible,"Unexpected visible UI");
            w.Close();
        }
        Console.WriteLine("Passed {0} assistant privacy and review layout checks.",checks);
    }
}
