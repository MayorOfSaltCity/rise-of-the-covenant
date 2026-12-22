import argparse,json,random
from pathlib import Path
import torch
from datasets import Dataset
from transformers import AutoTokenizer,AutoModelForCausalLM,Trainer,TrainingArguments,DataCollatorForLanguageModeling
from peft import LoraConfig,get_peft_model

def main():
    p=argparse.ArgumentParser()
    p.add_argument('--corpus',required=True)
    p.add_argument('--output',required=True)
    p.add_argument('--model',default='Qwen/Qwen2.5-0.5B-Instruct')
    p.add_argument('--epochs',type=int,default=2)
    p.add_argument('--seed',type=int,default=42)
    a=p.parse_args()
    rows=[json.loads(line) for line in Path(a.corpus).read_text(encoding='utf-8').splitlines() if line.strip()]
    for row in rows:
        if not all(isinstance(row.get(k),str) and row[k].strip() for k in ('song_id','album','text','rights_reference')):
            raise ValueError('Every record needs song_id, album, text and rights_reference')
    groups=sorted({r['song_id'] for r in rows})
    if len(groups)<10: raise ValueError('At least ten distinct authorized songs required')
    random.Random(a.seed).shuffle(groups)
    held=set(groups[:max(1,len(groups)//5)])
    tok=AutoTokenizer.from_pretrained(a.model)
    if tok.pad_token is None: tok.pad_token=tok.eos_token
    def dataset(part):
        return Dataset.from_list([{'text':r['text']} for r in rows if (r['song_id'] in held)==part]).map(lambda x:tok(x['text'],truncation=True,max_length=512),remove_columns=['text'])
    model=AutoModelForCausalLM.from_pretrained(a.model,torch_dtype=torch.bfloat16 if torch.cuda.is_available() and torch.cuda.is_bf16_supported() else torch.float32)
    model=get_peft_model(model,LoraConfig(r=8,lora_alpha=16,lora_dropout=.1,target_modules=['q_proj','v_proj'],task_type='CAUSAL_LM'))
    args=TrainingArguments(output_dir=a.output,num_train_epochs=a.epochs,per_device_train_batch_size=2,per_device_eval_batch_size=2,gradient_accumulation_steps=8,learning_rate=5e-5,eval_strategy='epoch',save_strategy='epoch',load_best_model_at_end=True,seed=a.seed,report_to='none',bf16=torch.cuda.is_available() and torch.cuda.is_bf16_supported())
    trainer=Trainer(model=model,args=args,train_dataset=dataset(False),eval_dataset=dataset(True),data_collator=DataCollatorForLanguageModeling(tok,mlm=False))
    trainer.train()
    metrics=trainer.evaluate()
    trainer.save_model(a.output)
    tok.save_pretrained(a.output)
    Path(a.output,'evaluation.json').write_text(json.dumps({'metrics':metrics,'held_out_song_ids':sorted(held),'base_model':a.model},indent=2))
if __name__=='__main__': main()
