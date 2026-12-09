from pathlib import Path
import os

def executable(tool):
    path = Path.home() / ".local/bin" / (tool + ".exe")
    if path.is_file():
        return path
    found = next((Path(d) / (tool + ".exe") for d in os.environ.get("PATH", "").split(os.pathsep)
                  if Path(d).is_absolute() and (Path(d) / (tool + ".exe")).is_file()), None)
    if not found:
        raise FileNotFoundError(f"找不到 {tool}，请检查 PATH")
    return Path(found)
