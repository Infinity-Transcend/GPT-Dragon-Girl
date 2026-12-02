using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckFormSwitch(string parent)
        {
            var directory=Path.Combine(parent,"forms");
            var app=new Companion(directory);
            app.State.Quiet=true;
            app.State.CharacterName="小满";
            app.State.Note="保留的手帐";
            app.State.HighScore=41;
            app.State.Postcards.Add(TravelRoute.All[0].Cards[0].Key);
            app.State.MusicRepeat=3;
            app.State.MusicFiles.Add(Path.Combine(directory,"music.wav"));
            app.State.LinkedThread=Guid.NewGuid().ToString("D");
            string binding=app.State.LinkedThread;
            var oldIdle=app.Art("idle");
            var background=app.Art("music-room");
            var house=new StudioWindow(app);
            var bells=new ArcadeWindow(app,true);
            var piano=new PianoWindow(app);
            try {
                house.ShowActivated=bells.ShowActivated=piano.ShowActivated=false;
                house.Show();bells.Show();piano.Show();
                bells.UpdateLayout();piano.UpdateLayout();house.UpdateLayout();
                var bellFace=FindChild<Image>(bells,im=>im.Source==app.Art("bell"));
                var pianoFace=FindChild<Image>(piano,im=>im.Source==app.Art("violin"));
                var entry=FindChild<TextBox>(house,t=>t.IsVisible && AutomationProperties.GetName(t).Contains("发消息"));
                entry.Text="还没发出的这句";
                var command=FindChild<Button>(house,b=>b.IsVisible && AutomationProperties.GetName(b)=="变为成熟形态");
                command.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                bool live=app.MatureForm && oldIdle!=app.Art("idle") && background==app.Art("music-room") &&
                    bellFace!=null && bellFace.Source==app.Art("bell") && pianoFace!=null && pianoFace.Source==app.Art("violin");
                Expect(live,"The home transform button changes open game portraits immediately and retains the room backdrop");
                var stored=new Companion(directory);
                Expect(stored.MatureForm && stored.PetName=="小满" && stored.State.Note=="保留的手帐" &&
                    stored.State.Postcards.Count==1 && stored.State.HighScore==41 && stored.State.MusicRepeat==3 &&
                    stored.State.MusicFiles.Count==1 && stored.State.LinkedThread==binding,
                    "Mature form is restored with the same character, chat binding, music library, postcards, journal and scores");
                var scenes=new HashSet<string>();
                foreach(var scene in ActionScene.All) for(int i=0;i<3;i++) {
                    var plate=app.Art(scene.Art(i));
                    if(plate.PixelHeight!=512 || !scenes.Add(Digest(Pixels(plate)))) throw new InvalidOperationException("Mature scene plate "+scene.Art(i));
                }
                Expect(scenes.Count==48,"Sixteen mature plays show 48 individually illustrated beats");
                foreach(var room in new[]{"gallery","echoes","games","music","stickers","travel","weather","planner","focus","journal","settings","home"}){
                    house.ShowPage(room);house.UpdateLayout();house.Refresh();
                }
                app.SetForm(false);
                Expect(oldIdle==app.Art("idle") && entry.IsVisible && entry.Text=="还没发出的这句" &&
                    bellFace.Source==app.Art("bell") && pianoFace.Source==app.Art("violin") && !new Companion(directory).MatureForm,
                    "All twelve rooms open in mature form and changing back preserves the unsent draft and active game windows");
                house.ShowPage("gallery");
                app.SetForm(true);app.SetForm(false);house.UpdateLayout();
                Expect(FindChild<Button>(house,b=>b.IsVisible && AutomationProperties.GetName(b)=="贝壳来电")!=null,
                    "A gallery already on screen returns to its original Q-form repertory after repeated switches");
            }finally{
                if(piano.IsLoaded)piano.Close();if(bells.IsLoaded)bells.Close();house.Close();
                app.Music.Dispose();
                foreach(var suffix in new[]{"",".bak",".tmp"}) File.Delete(Path.Combine(directory,"companion.xml"+suffix));
                if(Directory.Exists(directory)) Directory.Delete(directory);
            }
        }
    }
}
