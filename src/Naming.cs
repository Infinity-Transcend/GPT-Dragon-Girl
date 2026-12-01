using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Xml;

namespace Lunaria
{
    public partial class PetState
    {
        public const string DefaultName = "龙娘";
        public string CharacterName = DefaultName;

        internal static string ValidName(string value)
        {
            if (value == null || value.Length > 64 || value.Any(c => char.IsControl(c) ||
                c == '\u2028' || c == '\u2029' || (c >= '\u202a' && c <= '\u202e') ||
                (c >= '\u2066' && c <= '\u2069'))) return null;
            try { value = XmlConvert.VerifyXmlChars(value).Trim(); }
            catch (XmlException) { return null; }
            return value.Length > 0 && value.Length <= 32 && new StringInfo(value).LengthInTextElements <= 16 ? value : null;
        }
    }

    public sealed partial class Companion : INotifyPropertyChanged
    {
        public string PetName { get { return State.CharacterName; } }
        public event PropertyChangedEventHandler PropertyChanged;

        internal string RenamePet(string input)
        {
            string name = PetState.ValidName(input);
            if (name == null) return "请填写 1 到 16 个可显示的字符，名字请写在一行里。";
            string old = PetName;
            State.CharacterName = name;
            Save();
            if (storeError) { State.CharacterName = old; return "暂时无法保存名字，请稍后再试。"; }
            if (tray != null) tray.Text = name + " · 桌面伙伴";
            var changed = PropertyChanged;
            if (changed != null) changed(this, new PropertyChangedEventArgs("PetName"));
            return null;
        }

        // Bind only authored labels. Chat transcripts, drafts and other user text stay literal.
        internal T NameOn<T>(T control, DependencyProperty property, string format) where T : DependencyObject
        {
            BindingOperations.SetBinding(control, property, new Binding("PetName") {
                Source = this, Mode = BindingMode.OneWay, StringFormat = format
            });
            return control;
        }
        internal TextBlock NameLabel(TextBlock label, string format = "{0}")
        {
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            NameOn(label, TextBlock.TextProperty, format);
            label.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text") { Source = label });
            return label;
        }
    }

    public partial class StudioWindow
    {
        private Border NamingCard()
        {
            var card = new StackPanel();
            card.Children.Add(Section("给她起个名字", ""));
            var row = new DockPanel { Margin = new Thickness(0,10,0,0) };
            var input = Entry("桌宠名字", false);
            input.MaxLength = 64;
            input.Text = app.PetName;
            var status = Label("", 12, Muted);
            Action save = delegate {
                var error = app.RenamePet(input.Text);
                status.Text = error ?? ("以后就叫我" + app.PetName + "吧！");
                if (error == null) input.Text = app.PetName;
            };
            var button = Pill("保存名字", save, false);
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button); row.Children.Add(input);
            input.KeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e) {
                if (e.Key != System.Windows.Input.Key.Enter || ImeComposing(e)) return;
                e.Handled = true; save();
            };
            card.Children.Add(row); card.Children.Add(status);
            return Card(card);
        }
    }
}
