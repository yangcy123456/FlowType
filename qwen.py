import os, sys, json
os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1", HF_HUB_DISABLE_TELEMETRY="1",HF_HUB_DISABLE_PROGRESS_BARS="1")
sys.stdout.reconfigure(encoding="utf-8")
req=json.loads(sys.stdin.buffer.read().decode("utf-8-sig"))
import torch
from transformers import AutoTokenizer, AutoModelForCausalLM
torch.set_num_threads(6)
path=req["path"]
gpu=torch.cuda.is_available() and torch.cuda.mem_get_info()[0] > (5800 if "2B" in path else 2800)*1024**2
device="cuda" if gpu else "cpu"
tok=AutoTokenizer.from_pretrained(path,local_files_only=True)
ids=tok.apply_chat_template([{"role":"user","content":req["instruction"]+"\n\n原文：\n"+req["text"]}],tokenize=True,add_generation_prompt=True,enable_thinking=False,return_tensors="pt",return_dict=True)
if ids["input_ids"].shape[1]>8192: raise ValueError("输入超过 8192 tokens，请分段处理")
model=AutoModelForCausalLM.from_pretrained(path,local_files_only=True,dtype=torch.bfloat16 if gpu else torch.float32).eval().to(device)
with torch.inference_mode():
    out=model.generate(**ids.to(device),max_new_tokens=1024,do_sample=False)
print(tok.decode(out[0,ids["input_ids"].shape[1]:],skip_special_tokens=True).strip())
