#!/usr/bin/env python3
"""Tự kiểm chứng fault_proxy với server giả (4-byte big-endian length + UTF-8 JSON).
Đây là kiểm tra CÔNG CỤ QA, không phải kiểm thử sản phẩm."""
import asyncio, json, struct, subprocess, sys, os, time
HERE=os.path.dirname(os.path.abspath(__file__))
def frame(o): b=json.dumps(o).encode(); return struct.pack(">I",len(b))+b
async def read_frame(r):
    h=await r.readexactly(4); n=struct.unpack(">I",h)[0]; return json.loads(await r.readexactly(n))
received=[]
async def fake_server(r,w):
    try:
        while True:
            m=await read_frame(r); received.append(m); w.write(frame({"ack":m["operationId"]})); await w.drain()
    except Exception: pass
async def run(mode_args, scenario):
    srv=await asyncio.start_server(fake_server,"127.0.0.1",15000)
    proc=subprocess.Popen([sys.executable,os.path.join(HERE,"fault_proxy.py"),"--listen","127.0.0.1:16000","--target","127.0.0.1:15000"]+mode_args,stdout=subprocess.DEVNULL)
    await asyncio.sleep(0.6)
    try: return await scenario()
    finally:
        proc.kill(); srv.close(); await asyncio.sleep(0.2)
async def t_fragment():
    received.clear(); r,w=await asyncio.open_connection("127.0.0.1",16000)
    for i in range(3): w.write(frame({"operationId":f"OP-{i}","pad":"x"*40}))   # sticky + fragmented
    await w.drain(); acks=[(await asyncio.wait_for(read_frame(r),5))["ack"] for _ in range(3)]
    assert acks==["OP-0","OP-1","OP-2"] and len(received)==3, (acks,received); w.close()
async def t_drop_ack():
    received.clear(); r,w=await asyncio.open_connection("127.0.0.1",16000); w.write(frame({"operationId":"OP-X"})); await w.drain()
    try: await asyncio.wait_for(read_frame(r),1.0); raise AssertionError("ACK leaked")
    except asyncio.TimeoutError: pass
    assert [m["operationId"] for m in received]==["OP-X"]  # server đã nhận/commit giả lập, client không thấy ACK
async def t_cut():
    r,w=await asyncio.open_connection("127.0.0.1",16000); t=time.time()
    d=await asyncio.wait_for(r.read(10),3); assert d==b"" and 0.4<time.time()-t<1.5, time.time()-t
async def t_flap():
    r,w=await asyncio.open_connection("127.0.0.1",16000); w.write(frame({"operationId":"A"})); await w.drain()
    assert (await read_frame(r))["ack"]=="A"
    d=await asyncio.wait_for(r.read(10),3); assert d==b""            # bị ngắt khi DOWN
    await asyncio.sleep(0.2)
    try:
        r2,w2=await asyncio.open_connection("127.0.0.1",16000); w2.write(frame({"operationId":"B"})); await w2.drain()
        d=await asyncio.wait_for(r2.read(10),1); assert d==b""       # đang DOWN -> từ chối
    except (ConnectionError,asyncio.TimeoutError): pass
async def main():
    for name,args,sc in [("fragment",["--fragment","3"],t_fragment),("drop-s2c",["--drop-s2c"],t_drop_ack),("cut-after",["--cut-after","700"],t_cut),("flap",["--flap","300,800,1"],t_flap)]:
        await run(args,sc); print("PASS selftest:",name)
asyncio.run(main())
