# Third-party notices

## Included source

The Python modules under `src/qq/music_unlock` are adapted from [HRuiCcc/music-geshizhuanhuan](https://github.com/HRuiCcc/music-geshizhuanhuan). The upstream [MIT copyright notice and permission text](src/qq/LICENSE) are retained. The adapter runs locally.

## External tools, packages and weights

The repository does not redistribute the following binaries or model weights. Their respective terms apply independently of this project's MIT license.

| Project | Purpose |
| --- | --- |
| [FFmpeg and FFprobe](https://ffmpeg.org/legal.html) | Media processing and verification. Licensing depends on build options. |
| [libarchive](https://github.com/libarchive/libarchive) | Archive handling through Windows tar and archiveint.dll |
| [OpenAI Whisper](https://github.com/openai/whisper) · [faster-whisper](https://github.com/SYSTRAN/faster-whisper) · [Tiny weights](https://huggingface.co/Systran/faster-whisper-tiny) | Offline speech recognition |
| [UVR models](https://github.com/TRvlvr/model_repo/releases/tag/all_public_uvr_models) · [model parameters](https://github.com/TRvlvr/application_data/blob/main/mdx_model_data/model_data.json) | UVR-MDX-NET-Inst_HQ_3 instrumental separation |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) · [NumPy](https://numpy.org/) | CPU, optional DirectML inference, and numerical processing |
| [Mutagen](https://github.com/quodlibet/mutagen) | Optional audio metadata extraction, GPL-2.0-or-later |
| [QM Unlock](https://github.com/mary20050520/qmunlock) | Optional independent desktop app. The launcher looks for `QM Unlock/qmunlock-desktop.exe` and requests confirmation. The third-party application can access local login state and use the network. |

Review the terms of the dependencies and weights before distributing a bundled build. Model checksums and download locations are recorded in [setup.ps1](setup.ps1).

## Mobile distribution

The Android package and gh-pages deployment additionally include separate FFmpeg WebAssembly, Transformers.js, ONNX Runtime, Whisper and fflate distributions. See [mobile notices](mobile/web/NOTICE.txt) for upstream source and licensing. Optional subtitle translation uses MyMemory only after confirmation.
