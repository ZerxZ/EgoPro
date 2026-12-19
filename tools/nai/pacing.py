"""同一工作区串行生成，独立进程也沿用上一次结束后的冷却时间。"""
from contextlib import contextmanager
import os
import secrets
import time


@contextmanager
def generation_slot(directory):
    with (directory / ".generation.lock").open("a+b") as lock:
        try:
            if os.name == "nt":
                import msvcrt
                lock.seek(0)
                msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(lock.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError as exc:
            raise ValueError("已有生成任务，未发起新请求。") from exc
        until = directory / ".next-generation"
        if until.exists():
            wait = float(until.read_text("ascii")) - time.time()
            if wait > 20:
                raise ValueError("冷却记录异常，请核对本机时间。")
            if wait > 0:
                print(f"等待 {wait:.1f} 秒后生成。", flush=True)
                time.sleep(wait)
        try:
            yield
        finally:
            # 失败也要冷却。持锁写完时间戳再关闭文件，避免下一个进程抢跑。
            delay = 15 + secrets.randbelow(5001) / 1000
            temp = until.with_suffix(".tmp")
            temp.write_text(str(time.time() + delay), encoding="ascii")
            temp.replace(until)
