#!/usr/bin/env python3
"""Reproduce the optional CC0 preview loop from the original downloaded Ogg."""
import argparse
import array
import hashlib
from pathlib import Path
import subprocess
import sys
import tempfile
import wave

SOURCE_SHA256 = '99607b996cc43c1891afcbf7c2c8d8aad1009266cea358d4753e3c50b1332d36'
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('source', type=Path, help='original flowerbed_fields.ogg')
parser.add_argument('output', type=Path, help='new output Ogg; never overwrites')
args = parser.parse_args()
if not args.source.is_file() or hashlib.sha256(args.source.read_bytes()).hexdigest() != SOURCE_SHA256:
    sys.exit('Source does not match the documented original')
if args.output.exists(): sys.exit('Output already exists')
with tempfile.TemporaryDirectory(prefix='snake-audio-loop-') as directory:
    source = Path(directory) / 'source.wav'; loop = Path(directory) / 'loop.wav'
    subprocess.run(['ffmpeg', '-v', 'error', '-ss', '2.494', '-t', '26.483', '-i', str(args.source),
                    '-ac', '1', '-ar', '22050', '-c:a', 'pcm_s16le', str(source)], check=True)
    with wave.open(str(source), 'rb') as original:
        params = original.getparams()
        samples = array.array('h'); samples.frombytes(original.readframes(original.getnframes()))
    if sys.byteorder != 'little': samples.byteswap()
    n = 2205
    if params.nchannels != 1 or params.sampwidth != 2 or params.framerate != 22050 or len(samples) <= 2 * n:
        sys.exit('Unexpected decoded audio format')
    mixed = array.array('h', (max(-32768, min(32767, round(samples[-n+i] * (1 - i/(n-1)) + samples[i] * i/(n-1)))) for i in range(n)))
    result = samples[n:-n] + mixed
    if sys.byteorder != 'little': result.byteswap()
    with wave.open(str(loop), 'wb') as output:
        output.setparams(params); output.writeframes(result.tobytes())
    subprocess.run(['ffmpeg', '-v', 'error', '-i', str(loop), '-c:a', 'libvorbis', '-b:a', '40k', '-n', str(args.output)], check=True)
print('SHA-256:', hashlib.sha256(args.output.read_bytes()).hexdigest())
