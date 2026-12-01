using System;
using System.Collections.Generic;
using System.Linq;

namespace Lunaria
{
    // Session history is independent of the shuffle round. Going back or forward
    // through history should not put already drawn songs back into the round.
    internal sealed class MusicShuffle
    {
        readonly Random random;
        readonly HashSet<string> drawn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> history = new List<string>();
        int position = -1;

        internal MusicShuffle(Random random, string selected)
        {
            this.random = random;
            Select(selected);
        }

        internal string Current { get { return position < 0 ? "" : history[position]; } }

        internal void Select(string track)
        {
            if (string.IsNullOrEmpty(track)) return;
            if (string.Equals(Current,track,StringComparison.OrdinalIgnoreCase)) return;
            if (position+1 < history.Count) history.RemoveRange(position+1,history.Count-position-1);
            history.Add(track);
            if (history.Count > 4096) history.RemoveAt(0);
            position = history.Count-1;
            drawn.Add(track);
        }

        internal string Step(IList<string> library, int direction)
        {
            if (library.Count==0) return "";
            if (direction<0) {
                if (position>0) position--;
                return Current;
            }
            if (position+1<history.Count) return history[++position];
            var choices=library.Where(track=>!drawn.Contains(track)).ToList();
            if (choices.Count==0) {
                drawn.Clear();
                choices.AddRange(library.Where(track=>library.Count==1 ||
                    !string.Equals(track,Current,StringComparison.OrdinalIgnoreCase)));
            }
            string next=choices[random.Next(choices.Count)];
            Select(next);
            drawn.Add(next); // A single-song round can select the current track again.
            return next;
        }

        internal void Remove(string track)
        {
            drawn.Remove(track);
            for (int i=history.Count-1;i>=0;i--) {
                if (!string.Equals(history[i],track,StringComparison.OrdinalIgnoreCase)) continue;
                history.RemoveAt(i);
                if (i<=position) position--;
            }
        }
    }
}
