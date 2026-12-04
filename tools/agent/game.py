"""Drive Rogue Tower (Treasure Run mod) from the command line, for an AI player (docs/agent-guide.md).

Commands go through the dev console's file channel: a line written to console/in.txt runs in the game, and its
output is appended to console/out.txt, ending with '#done <command>'.

    python tools/agent/game.py launch [lanes] [castle]   start the game and a Treasure Run (kills a running game)
    python tools/agent/game.py "agent look"               run one console command and print its output
    python tools/agent/game.py wait                       wait until the running wave is over (prints the outcome)
    python tools/agent/game.py play <expand index>        start the next wave there, run it at speed 12, wait for its end
"""
import os
import subprocess
import sys
import time

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\Rogue Tower"
CONSOLE = os.path.join(GAME, "BepInEx", "plugins", "TreasureRun", "console")
IN, OUT = os.path.join(CONSOLE, "in.txt"), os.path.join(CONSOLE, "out.txt")


def _size():
    try:
        return os.path.getsize(OUT)
    except OSError:
        return 0


def run(command, timeout=60):
    """Runs one console command; returns its output (without the '#done' line)."""
    start = _size()
    with open(IN, "w", encoding="utf-8") as f:
        f.write(command + "\n")
    marker = "#done " + command
    deadline = time.time() + timeout
    while time.time() < deadline:
        time.sleep(0.3)
        if _size() < start:  # the console cleared its output
            start = 0
        with open(OUT, encoding="utf-8", errors="replace") as f:
            f.seek(start)
            text = f.read()
        if marker in text:
            lines = [l for l in text.split(marker)[0].splitlines() if l.strip() and not l.startswith("#auto")]
            return "\n".join(lines).strip()
    return f"(no answer to '{command}' within {timeout} s: is the game running? try 'launch')"


def status():
    return run("agent status")


def wait(timeout=1800):
    """Waits until no wave is running, then prints the status."""
    deadline = time.time() + timeout
    last = ""
    while time.time() < deadline:
        last = status()
        if "BETWEEN WAVES" in last or "gameover True" in last:
            run("agent speed 1")
            return last
        time.sleep(2)
    return "still fighting after the timeout: " + last


def launch(lanes="1", castle="rogue_tower"):
    subprocess.run(["taskkill", "/IM", "Rogue Tower.exe", "/F"], capture_output=True)
    time.sleep(2)
    open(OUT, "w").close()
    subprocess.Popen([os.path.join(GAME, "Rogue Tower.exe")], cwd=GAME, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(25)
    print(run(f"start {lanes} {castle} tr", timeout=90))
    time.sleep(12)  # the scene loads; the console clears in.txt while starting
    print(run("active UniverseLibCanvas 0"))
    print(run("agent look"))


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return
    cmd = sys.argv[1]
    if cmd == "launch":
        launch(*sys.argv[2:4])
    elif cmd == "wait":
        print(wait())
    elif cmd == "play":
        idx = sys.argv[2] if len(sys.argv) > 2 else "0"
        print(run(f"agent expand {idx}"))
        print(run("agent speed 12"))
        # The wave starts a frame later: wait until it is seen running (or a few seconds pass).
        t0 = time.time()
        while time.time() - t0 < 4 and "FIGHTING" not in status():
            time.sleep(0.3)
        print(wait())
    else:
        print(run(" ".join(sys.argv[1:])))


if __name__ == "__main__":
    main()
