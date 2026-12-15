#!/usr/bin/env python3
"""TCP fault-injection proxy cho QA Lab 6 Đề A (không cần quyền tắt network adapter).

Client -> proxy -> Server. Dùng để mô phỏng:
  --drop-s2c        : nuốt dữ liệu Server->Client (ACK bị mất sau khi Server đã commit)  [TC-PERSIST-001]
  --blackhole       : giữ kết nối nhưng không chuyển dữ liệu 2 chiều (heartbeat timeout)  [TC-NET-006]
  --cut-after MS    : đóng kết nối MS ms sau khi nối (ngắt giữa lúc sync)                  [D5]
  --fragment N      : cắt dữ liệu Client->Server thành mảnh <=N byte, có delay             [TC-NET-001]
  --flap UP,DOWN,N  : N chu kỳ (bắt đầu từ kết nối đầu tiên): cho phép UP ms rồi ngắt hết kết nối + từ chối nối DOWN ms   [D5 giả lập]
Ví dụ: python fault_proxy.py --listen 0.0.0.0:6000 --target 192.168.1.10:5000 --flap 1000,2000,3
Log có timestamp ISO ra stdout (dùng làm evidence).
"""
import asyncio, argparse, time, datetime

def log(*a): print(datetime.datetime.now().isoformat(timespec="milliseconds"), *a, flush=True)

class State:
    def __init__(s, a): s.a=a; s.blocked=False; s.writers=set(); s.bytes_c2s=0; s.bytes_s2c=0; s.flap_started=False

async def pipe(r, w, st, direction, conn):
    a = st.a
    try:
        while True:
            data = await r.read(65536)
            if not data: break
            if a.blackhole: continue
            if direction == "s2c":
                if a.drop_s2c: log(conn, "DROP s2c", len(data), "bytes"); continue
                st.bytes_s2c += len(data)
            else:
                st.bytes_c2s += len(data)
                if a.fragment:
                    for i in range(0, len(data), a.fragment):
                        w.write(data[i:i+a.fragment]); await w.drain(); await asyncio.sleep(a.fragment_delay/1000)
                    continue
            w.write(data); await w.drain()
    except (ConnectionError, asyncio.CancelledError): pass
    finally:
        try: w.close()
        except Exception: pass

async def handle(cr, cw, st):
    a = st.a; conn = f"conn#{id(cw)%10000}"
    if st.blocked: log(conn, "REJECT (flap down)"); cw.close(); return
    if a.flap and not st.flap_started: st.flap_started=True; asyncio.create_task(flapper(st))  # flap bắt đầu từ kết nối đầu tiên
    try: sr, sw = await asyncio.open_connection(a.t_host, a.t_port)
    except OSError as e: log(conn, "target unreachable", e); cw.close(); return
    log(conn, "OPEN"); st.writers |= {cw, sw}
    tasks = [asyncio.create_task(pipe(cr, sw, st, "c2s", conn)), asyncio.create_task(pipe(sr, cw, st, "s2c", conn))]
    if a.cut_after:
        async def cutter():
            await asyncio.sleep(a.cut_after/1000); log(conn, f"CUT after {a.cut_after}ms")
            cw.close(); sw.close()
        tasks.append(asyncio.create_task(cutter()))
    await asyncio.wait(tasks, return_when=asyncio.FIRST_COMPLETED)
    for t in tasks: t.cancel()
    cw.close(); sw.close(); st.writers -= {cw, sw}; log(conn, "CLOSED")

async def flapper(st):
    up, down, n = st.a.flap
    for i in range(1, n+1):
        log(f"FLAP cycle {i}/{n}: UP for {up}ms"); st.blocked=False; await asyncio.sleep(up/1000)
        log(f"FLAP cycle {i}/{n}: DOWN for {down}ms (drop all connections)"); st.blocked=True
        for w in list(st.writers): w.close()
        await asyncio.sleep(down/1000)
    st.blocked=False; log("FLAP finished: link UP (stable)")

async def main(a):
    st = State(a)
    srv = await asyncio.start_server(lambda r,w: handle(r,w,st), a.l_host, a.l_port)
    log("proxy listening", a.listen, "->", a.target, vars(a))
    async with srv:
        if a.run_seconds: await asyncio.sleep(a.run_seconds)
        else: await srv.serve_forever()

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--listen", required=True); p.add_argument("--target", required=True)
    p.add_argument("--drop-s2c", action="store_true"); p.add_argument("--blackhole", action="store_true")
    p.add_argument("--cut-after", type=int, default=0); p.add_argument("--fragment", type=int, default=0)
    p.add_argument("--fragment-delay", type=int, default=5)
    p.add_argument("--flap", type=lambda s: tuple(int(x) for x in s.split(",")), default=None, help="UP_MS,DOWN_MS,CYCLES")
    p.add_argument("--run-seconds", type=int, default=0)
    a = p.parse_args()
    a.l_host, lp = a.listen.rsplit(":",1); a.l_port=int(lp); a.t_host, tp = a.target.rsplit(":",1); a.t_port=int(tp)
    asyncio.run(main(a))
