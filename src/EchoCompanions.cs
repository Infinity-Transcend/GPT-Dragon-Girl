using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Lunaria
{
    public class EchoSeat
    {
        public int Id;
        public double Left=double.NaN,Top=double.NaN;
        internal bool Placed {get {return Math.Abs(Left)<=1000000 && Math.Abs(Top)<=1000000;}}
    }
    public partial class PetState
    {
        public List<EchoSeat> EchoSeats=new List<EchoSeat>();
        internal void NormalizeEchoes()
        {
            var seen=new HashSet<int>();
            EchoSeats=(EchoSeats ?? new List<EchoSeat>()).Where(s=>s!=null && s.Id>0 &&
                s.Id<=Companion.MaxEchoes && seen.Add(s.Id)).ToList();
        }
    }
    public sealed partial class Companion
    {
        internal const int MaxEchoes=3;
        internal static string EchoName(int id){return id==1?"铃音":id==2?"星笺":id==3?"绒雪":"本体";}
        internal int EchoCount {get{return State.EchoSeats.Count;}}
        internal int[] EchoIds {get{return State.EchoSeats.Select(s=>s.Id).OrderBy(id=>id).ToArray();}}
        internal bool EchoExists(int id){return State.EchoSeats.Any(s=>s.Id==id);}
        readonly Dictionary<int,PetWindow> echoes=new Dictionary<int,PetWindow>();
        readonly Dictionary<int,EchoContact> contacts=new Dictionary<int,EchoContact>();
        readonly EchoDeck duets=new EchoDeck();
        readonly Stopwatch encounterClock=Stopwatch.StartNew();
        DispatcherTimer echoTimer;
        bool echoesAttached,echoesClosing;
        double nextMeeting,responseAt,meetingEnd,nextShellCheck;
        bool shellAllowsDuet;
        EchoDuet meeting;
        PetWindow speaker,listener;
        int speakerVersion,listenerVersion;
        internal bool EchoEncounterActive {get{return meeting!=null;}}

        internal void RestoreEchoes()
        {
            if(pet==null || echoesAttached)return;
            echoesAttached=true;
            pet.IsVisibleChanged+=PrimaryVisibility;
            foreach(var seat in State.EchoSeats.ToArray())CreateEcho(seat);
            SyncEchoTimer();
        }
        void PrimaryVisibility(object sender,DependencyPropertyChangedEventArgs args)
        {
            if(echoesClosing || quitting)return;
            if(!pet.IsVisible){EndMeeting();contacts.Clear();}
            foreach(var echo in echoes.Values){
                if(pet.IsVisible)echo.Show();else echo.Hide();
            }
            SyncEchoTimer();
        }
        void SyncEchoTimer()
        {
            if(echoTimer==null && echoes.Count!=0){
                echoTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(110)};
                echoTimer.Tick+=PollEchoes;
            }
            if(echoTimer!=null)echoTimer.IsEnabled=echoes.Count!=0 && pet!=null && pet.IsVisible && !quitting;
        }
        void CreateEcho(EchoSeat seat)
        {
            if(echoes.ContainsKey(seat.Id))return;
            var echo=new PetWindow(this,seat);
            echoes.Add(seat.Id,echo);
            echo.SetBasePose(FocusStatus!="idle"?"focus":State.Sleeping?"sleep":"idle");
            if(pet.IsVisible)echo.Show();
        }
        internal bool AddEcho()
        {
            return AddEcho(Enumerable.Range(1,MaxEchoes).FirstOrDefault(id=>!EchoExists(id)));
        }
        internal bool AddEcho(int id)
        {
            if(id<1 || id>MaxEchoes || EchoExists(id))return false;
            var seat=new EchoSeat{Id=id};
            State.EchoSeats.Add(seat);
            if(pet!=null){
                if(!echoesAttached)RestoreEchoes();else CreateEcho(seat);
                if(!pet.IsVisible)pet.Show();
                SyncEchoTimer();
            }
            Save();return true;
        }
        internal bool RemoveEcho(int id)
        {
            if(State.EchoSeats.RemoveAll(s=>s.Id==id)==0)return false;
            PetWindow echo;
            if(echoes.TryGetValue(id,out echo)){
                if(speaker==echo || listener==echo)EndMeeting();
                echoes.Remove(id);echo.Close();
            }
            for(int i=0;i<=MaxEchoes;i++) contacts.Remove(PairKey(i,id));
            SyncEchoTimer();Save();return true;
        }
        internal void RemoveAllEchoes()
        {
            foreach(var id in EchoIds)RemoveEcho(id);
        }
        internal void RecallEchoes()
        {
            if(pet==null)return;
            if(!pet.IsVisible)pet.Show();
            EndMeeting();contacts.Clear();nextMeeting=encounterClock.Elapsed.TotalSeconds+3;
            foreach(var echo in echoes.Values.OrderBy(w=>w.EchoId))echo.MoveBeside(pet);
            Save();
        }
        internal void ApplyEchoSettings()
        {
            foreach(var echo in echoes.Values)echo.ApplySettings();
        }
        internal void UpdateEchoPoses()
        {
            EndMeeting();
            foreach(var echo in echoes.Values)echo.SetBasePose(FocusStatus!="idle"?"focus":State.Sleeping?"sleep":"idle");
        }
        internal void CloseEchoes()
        {
            echoesClosing=true;EndMeeting();
            if(echoTimer!=null){echoTimer.Stop();echoTimer.Tick-=PollEchoes;echoTimer=null;}
            if(echoesAttached && pet!=null)pet.IsVisibleChanged-=PrimaryVisibility;
            foreach(var echo in echoes.Values){echo.StoreEchoPosition();echo.Close();}
            echoes.Clear();contacts.Clear();echoesAttached=false;
        }
        internal void PlaceNewEcho(PetWindow echo){if(pet!=null)echo.MoveBeside(pet);}
        internal void PatEcho(PetWindow echo,TouchRhythm rhythm,int count,TouchArea area=TouchArea.Any)
        {
            if(State.Sleeping || FocusStatus!="idle")return;
            if(!rhythm.Register(encounterClock.Elapsed.TotalSeconds,count))return;
            if(rhythm.Stage==0 && rng.Next(3)==0){
                string key=echo.EchoId==1?"bell":echo.EchoId==2?"origami":"pat-wing";
                string words=echo.EchoId==1?"听见啦！铃音用一声小铃回你的拍子。":
                    echo.EchoId==2?"星笺收到。我把这个小纸角折进去，写上今天的日期。":
                    "找得到绒雪吗？给你看半张脸，另一半还在翅膀后面笑呢。";
                if(MatureForm) words=echo.EchoId==1?"借我一拍。你落指，我落铃，我们便算合奏过了。":
                    echo.EchoId==2?"你看，折痕里藏得住今日的一个小念头。替你收好了。":
                    "翼缘摸起来微凉吧？靠里一些，这里暖和。";
                echo.Say(rhythm.Speak?words:null,key);return;
            }
            string pose=voice.TouchPose(rhythm.Stage,area);
            echo.ContactPose(pose,rhythm.Speak?voice.TouchWords(pose,State):null,true);
        }
        static int PairKey(int a,int b){return Math.Min(a,b)*4+Math.Max(a,b);}
        void EndMeeting()
        {
            if(speaker!=null)speaker.FinishDuet(speakerVersion);
            if(listener!=null)listener.FinishDuet(listenerVersion);
            meeting=null;speaker=listener=null;
        }
        void PollEchoes(object sender,EventArgs args)
        {
            double now=encounterClock.Elapsed.TotalSeconds;
            if(pet==null || !pet.IsVisible || State.Sleeping || FocusStatus!="idle" || SceneRunning || ArcadeEngaged || alarmNotice!=null){
                EndMeeting();return;
            }
            if(meeting!=null){
                if(!speaker.InDuet(speakerVersion) || !listener.InDuet(listenerVersion) || now>=meetingEnd){EndMeeting();}
                if(meeting!=null && now>=responseAt){
                    speaker.DuetWords(null);listener.DuetWords(meeting.Reply(MatureForm));responseAt=double.PositiveInfinity;
                }
            }
            var windows=new List<PetWindow>{pet};windows.AddRange(echoes.Values);
            for(int i=0;i<windows.Count;i++){
                var a=windows[i];Rect ar;if(!a.TryBounds(out ar))continue;
                for(int j=i+1;j<windows.Count;j++){
                    var b=windows[j];Rect br;if(!b.TryBounds(out br))continue;
                    int pair=PairKey(a.EchoId,b.EchoId);
                    EchoContact latch;
                    if(!contacts.TryGetValue(pair,out latch))contacts[pair]=latch=new EchoContact();
                    bool ready=meeting==null && nextMeeting<=now && a.AcceptsDuet && b.AcceptsDuet;
                    if(ready && !a.RecentlyDropped && !b.RecentlyDropped && EchoContact.BodyDistance(ar,br)<=1){
                        if(now>=nextShellCheck){shellAllowsDuet=DesktopAcceptsAwareness();nextShellCheck=now+4;}
                        ready=shellAllowsDuet;
                    }
                    if(!latch.Observe(ar,br,now,ready))continue;
                    bool left=a.OnLeftOf(b,ar,br);
                    speaker=left?a:b;listener=left?b:a;
                    meeting=duets.Draw(rng,EchoDeck.Affinity(a.EchoId,b.EchoId));
                    speakerVersion=speaker.StartDuet(meeting.LeftPose,meeting.Greeting(MatureForm));
                    listenerVersion=listener.StartDuet(meeting.RightPose,null);
                    speaker.MakeRoomForDuet(listener,meeting.ImageCenterSpacing);
                    responseAt=now+2.25;meetingEnd=now+5.5;nextMeeting=now+11;
                }
            }
        }
    }
}
