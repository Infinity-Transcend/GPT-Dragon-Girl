"""Rebuild the embedded stereo piano from the four pinned VSCO 2 CE recordings.

Pass the upstream 'Keys/Upright Piano' directory; Python 3.12, standard library.
"""
import array
import audioop
import hashlib
import struct
import sys
import wave
from pathlib import Path


SAMPLES = {
    20: (61, "dc314226819e7af0768cd7fc08933f5e5b550083145e05af630fd7556f4d3913"),
    22: (65, "9a4e03fa389b7e59ea6b3a6719eef52be8d607844283c7163662030f57b60942"),
    24: (69, "a00ae1a2b2a78c154b067a9709afc1ce2d3be9f08d9f4ad3c9c869a7db80eb75"),
    26: (73, "4e668e75c3922c79ef06bd46806224dbf8dbfa0be1569847a1cd17e573a967ec"),
}
RATE = 32000


def prepare(source):
    output = bytearray(struct.pack("<8sii", b"DDPIANO1", RATE, len(SAMPLES)))
    for index, (root, digest) in SAMPLES.items():
        path = source / f"Player_dyn2_rr1_{index:03}.wav"
        if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
            raise ValueError(f"Unexpected source recording: {path.name}")
        with wave.open(str(path)) as recording:
            data = audioop.lin2lin(recording.readframes(recording.getnframes()), 3, 2)
            data, _ = audioop.ratecv(data, 2, 2, recording.getframerate(), RATE, None)
        audio = array.array("h", data)
        onset = next(i for i in range(0, RATE) if max(abs(audio[2*i]), abs(audio[2*i+1])) >= 96)
        start = max(0, onset - 48)
        audio = audio[2*start:2*(start + 8*RATE)]
        frames = len(audio)//2
        gain = 12800 / max(map(abs, audio))
        for frame in range(frames):
            envelope = gain * min(1, frame/48, (frames-1-frame)/8000)
            audio[2*frame] = round(audio[2*frame]*envelope)
            audio[2*frame+1] = round(audio[2*frame+1]*envelope)
        if sys.byteorder != "little":
            audio.byteswap()
        output.extend(struct.pack("<ii", root, frames))
        output.extend(audio.tobytes())
    return output


if __name__ == "__main__":
    bank = Path(__file__).resolve().parents[1] / "assets" / "piano-upright.bank"
    bank.write_bytes(prepare(Path(sys.argv[1])))
