using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckMatureShared(string profile)
        {
            var isolated=Path.Combine(profile,"mature-activities");
            try { RunMatureActivities(isolated); }
            finally { CleanMatureProfile(isolated); }
        }

        static void RunMatureActivities(string isolated)
        {
            var app=new Companion(isolated);
            app.SetForm(true);
            app.State.ReducedMotion=true;
            app.State.GameMuted=true;
            var studio=new StudioWindow(app);
            try {
                // Realize the ScrollViewer templates, as in the original Windows room checks.
                foreach(string page in new[]{"home","music","travel","weather","planner","journal"}){
                    studio.ShowPage(page);
                    Snapshot(studio,"mature-"+page,null);
                }
                CheckMusicWindow(studio,app);
                CheckJournalControls(studio,app);
                PlannerChecks.Window(studio,app,Expect);
                CheckTravelWindow(studio,app,null);
                WeatherWindowChecks(studio,app,null);
                CheckStoryWindow(studio,null);
            } finally {studio.Close();app.Music.Dispose();}
            CheckStarRound(app,null);
            ArcadeChecks.Run(app,(value,check)=>Expect(value,"Mature arcade / "+check),null);
            app.StartFocus(5);
            app.ToggleFocusPause();
            Expect(app.FocusStatus=="paused","Mature focus starts and pauses at the same deadline");
            app.ToggleFocusPause();
            Expect(app.FocusStatus=="running","Mature focus resumes after pause");
            app.StopFocus();app.Save();
            var saved=new Companion(isolated);
            Expect(saved.MatureForm && saved.State.ChimeBest>0 && saved.State.CanalBest>0 &&
                saved.State.Postcards.Contains("platformbell") && saved.State.Postcards.Contains("auroravial"),
                "A mature session persists its completed games and collected postcards together");
        }
    }
}
