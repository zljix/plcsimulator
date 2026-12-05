"""Loopback S7 server for the desktop test. Never packaged with the application."""
from contextlib import contextmanager
import ctypes
from pathlib import Path
import socket
import threading

from snap7.server import Server
from snap7.type import SrvArea


@contextmanager
def virtual_db(folder: Path):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    memory = (ctypes.c_uint8 * 24)()
    memory[:4] = b"R5B1"
    memory[4:6] = b"\xff\xfe"  # A nonzero frame left by an earlier session.
    server = Server(log=False)
    server.register_area(SrvArea.DB, 100, memory)
    server.start_to("127.0.0.1", port)
    stop = threading.Event()
    failures = []

    def scan():
        previous_start = False
        mode_file = folder / "test-mode.txt"
        try:
            while not stop.wait(.005):
                try:
                    mode = mode_file.read_text().strip() if mode_file.exists() else ""
                except (PermissionError, FileNotFoundError):
                    continue
                server.lock_area(SrvArea.DB, 100)
                try:
                    memory[:4] = b"FAIL" if mode == "wrong-db" else b"R5B1"
                    if mode == "stop" or mode == "wrong-db":
                        continue
                    bits = memory[6] if memory[7] == 1 else 0
                    start = bool(bits & 1)
                    if start and not previous_start:
                        memory[18] = (memory[18] + 1) & 255
                    previous_start = start
                    p1 = (memory[8] << 8) | memory[9]
                    memory[14] = bits
                    memory[15] = (int(start) | ((p1 >= 13824) << 1)) if mode == "program" else 0
                    memory[12:14] = memory[4:6]
                finally:
                    server.unlock_area(SrvArea.DB, 100)
        except Exception as exc:
            failures.append(exc)

    worker = threading.Thread(target=scan, daemon=True)
    worker.start()
    try:
        yield port
    finally:
        stop.set()
        worker.join(timeout=3)
        server.stop()
        server.destroy()
        if failures:
            raise failures[0]
