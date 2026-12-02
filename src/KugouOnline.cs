using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
#if KUGOU_SMTC
using Windows.Media.Control;
#endif

namespace Lunaria
{
    internal sealed class KugouStatus
    {
        internal string Executable="",Track="";
        internal bool Running,Responding,HasSession,Playing,CanToggle,CanNext,CanPrevious;
        internal string Description {
            get {
                if(HasSession)return (Playing?"正在播放":"酷狗媒体会话已连接")+(Track.Length>0?" · "+Track:"");
                if(Responding)return "酷狗客户端已响应。当前未提供系统播放控制，可在酷狗中选歌。";
                if(Running)return "酷狗进程已启动，正在等待播放窗口。";
                return Executable.Length>0?"已找到本机酷狗。":"本机未检测到酷狗，可使用网页版。";
            }
        }
    }

    internal enum KugouCommand { Toggle, Previous, Next }
    internal static class KugouOnline
    {
        const string OfficialHome="https://www.kugou.com/";
        internal static Uri Search(string input)
        {
            string query=(input??"").Trim();
            return new Uri(query.Length==0?OfficialHome:OfficialHome+"yy/html/search.html#searchType=song&searchKeyWord="+Uri.EscapeDataString(query));
        }
        internal static string ProgramFromRegistration(string command)
        {
            if(String.IsNullOrWhiteSpace(command))return "";
            string value=Environment.ExpandEnvironmentVariables(command.Trim());
            int end=value.StartsWith("\"")?value.IndexOf('"',1):value.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
            if(end<0)return "";
            string path=value.StartsWith("\"")?value.Substring(1,end-1):value.Substring(0,end+4);
            if(path.StartsWith(@"\\") || !Path.IsPathRooted(path) || !String.Equals(Path.GetFileName(path),"KuGou.exe",StringComparison.OrdinalIgnoreCase))return "";
            return path;
        }
        static string Installed()
        {
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
                try{
                    using(var root=RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot,view))
                    using(var key=root.OpenSubKey(@"kugou\shell\open\command")){
                        string file=ProgramFromRegistration(key==null?null:key.GetValue(null) as string);
                        if(File.Exists(file))return file;
                    }
                }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(IOException){}
            }
            return "";
        }
        internal static bool StartDesktop()
        {
            string file=Installed();if(file.Length==0)return false;
            using(var launched=Process.Start(new ProcessStartInfo(file){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(file)})){}
            return true;
        }
        delegate bool EnumWindow(IntPtr handle,IntPtr ignored);
        [DllImport("user32.dll")]static extern bool EnumWindows(EnumWindow callback,IntPtr ignored);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
        [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SendMessageTimeout(IntPtr handle,uint msg,IntPtr wParam,IntPtr lParam,uint flags,uint timeout,out IntPtr reply);
        static KugouStatus LocalStatus()
        {
            var result=new KugouStatus{Executable=Installed()};
            if(result.Executable.Length==0)return result;
            string directory=Path.GetDirectoryName(result.Executable)+Path.DirectorySeparatorChar;
            var ids=new System.Collections.Generic.HashSet<uint>();
            foreach(var process in Process.GetProcessesByName("KuGou")){
                using(process){
                    try{
                        string filename=process.MainModule.FileName;
                        if(filename.StartsWith(directory,StringComparison.OrdinalIgnoreCase))ids.Add((uint)process.Id);
                    }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}catch(NotSupportedException){}
                }
            }
            result.Running=ids.Count>0;
            if(result.Running)EnumWindows(delegate(IntPtr handle,IntPtr ignored){
                uint pid;GetWindowThreadProcessId(handle,out pid);
                if(!ids.Contains(pid))return true;
                IntPtr reply;
                // WM_NULL tests the target's message loop without activating it or changing the song.
                result.Responding=SendMessageTimeout(handle,0,IntPtr.Zero,IntPtr.Zero,2,140,out reply)!=IntPtr.Zero;
                return !result.Responding;
            },IntPtr.Zero);
            return result;
        }
        internal static bool IsKugouPlayer(string id)
        {
            if(String.IsNullOrWhiteSpace(id))return false;
            string name=id.ToLowerInvariant();
            return name=="kugou" || name=="kugou.exe" || name.Contains("kugoumusic") ||
                   name.EndsWith(@"\kugou.exe") || name.EndsWith(".kugou.exe") || name.Contains("酷狗音乐");
        }
        internal static async Task<KugouStatus> InspectAsync()
        {
            var status=await Task.Run((Func<KugouStatus>)LocalStatus).ConfigureAwait(false);
#if KUGOU_SMTC
            try{
                var session=await FindSession().ConfigureAwait(false);
                if(session!=null){
                    var info=session.GetPlaybackInfo();var flags=info.Controls;
                    status.HasSession=true;
                    status.Playing=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    status.CanToggle=status.Playing?flags.IsPauseEnabled:flags.IsPlayEnabled;
                    status.CanNext=flags.IsNextEnabled;status.CanPrevious=flags.IsPreviousEnabled;
                    var properties=await session.TryGetMediaPropertiesAsync();
                    status.Track=properties.Title??"";
                }
            }catch(Exception){/* Older Windows and players without transport controls still support desktop/web playback. */}
#endif
            return status;
        }
#if KUGOU_SMTC
        static async Task<GlobalSystemMediaTransportControlsSession> FindSession()
        {
            var manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            return manager.GetSessions().FirstOrDefault(item=>IsKugouPlayer(item.SourceAppUserModelId));
        }
#endif
        internal static async Task<bool> SendAsync(KugouCommand command)
        {
#if KUGOU_SMTC
            try{
                var session=await FindSession().ConfigureAwait(false);
                if(session==null)return false;
                var info=session.GetPlaybackInfo();var flags=info.Controls;
                if(command==KugouCommand.Previous)return flags.IsPreviousEnabled && await session.TrySkipPreviousAsync();
                if(command==KugouCommand.Next)return flags.IsNextEnabled && await session.TrySkipNextAsync();
                if(info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    return flags.IsPauseEnabled && await session.TryPauseAsync();
                return flags.IsPlayEnabled && await session.TryPlayAsync();
            }catch(Exception){return false;}
#else
            return await Task.FromResult(false);
#endif
        }
    }
}
