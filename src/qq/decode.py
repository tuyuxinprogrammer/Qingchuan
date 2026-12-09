"""Local adapter for HRuiCcc/music-geshizhuanhuan (MIT, see LICENSE)."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from music_unlock.formats.qmc import QmcDecoder, DecodeOptions, KeyError_

def main():
    source, target = map(Path, sys.argv[1:3])
    opts = DecodeOptions()
    if len(sys.argv) == 4:
        keyfile = Path(sys.argv[3])
        if keyfile.suffix.lower() in ('.txt', '.ekey', '.key'):
            if keyfile.stat().st_size > 16384:
                return 4
            opts.ekey = keyfile.read_text(encoding='utf-8-sig').strip()
        else:
            opts.ekey_db = keyfile
    try:
        audio = QmcDecoder().decode(source, opts)
    except KeyError_:
        return 3
    if audio.container not in {'ogg','flac','wav','mp3','m4a'}:
        return 4
    with target.open('xb') as stream:
        stream.write(audio.payload)
    print(audio.container)
    return 0

if __name__ == '__main__':
    try:
        sys.exit(main())
    except Exception:
        sys.exit(4)
