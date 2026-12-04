(function(){'use strict';
 const $=id=>document.getElementById(id),text=JSON.parse($('bin-text').textContent),t=k=>text[k]||k;
 const modal=()=>KTModal.getInstance($('bin-modal'))||new KTModal($('bin-modal'));
 const base='/Inventory/WarehouseBins/',token=document.querySelector('input[name="__RequestVerificationToken"]').value;
 let action,row;
 async function api(path,data){const r=await fetch(base+path,{credentials:'same-origin',headers:{'Content-Type':'application/json','RequestVerificationToken':token},...(data?{method:'POST',body:JSON.stringify(data)}:{})});const result=await r.json();if(!r.ok)throw new Error(result.message);return result;}
 function visible(id,on){$(id).classList.toggle('hidden',!on);}
 function summarize(){ $('bin-confirm-summary').textContent=action==='Move'?t('From')+': '+($('bin-from').value||t('Unassigned'))+' → '+t('To')+': '+($('bin-to').selectedOptions[0]?.textContent||t('Unassigned')):''; }
 async function open(kind,tr){action=kind;row=tr;$('bin-form-error').textContent='';$('bin-dialog-title').textContent=t(kind);$('bin-name').value=tr?.dataset.name||'';$('bin-from').value=tr?.dataset.location||t('Unassigned');$('bin-reason').value='';$('bin-remark').value='';$('bin-confirm-summary').textContent='';
  visible('bin-name-wrap',kind==='Create'||kind==='Edit');visible('bin-from-wrap',kind==='Move');visible('bin-to-wrap',kind==='Create'||kind==='Move');visible('bin-reason-wrap',['Move','Retire','Reactivate'].includes(kind));visible('bin-remark-wrap',kind==='Move');visible('bin-move-help',kind==='Move');visible('bin-history',kind==='History');visible('bin-submit',kind!=='History');
  if(kind==='Create'||kind==='Move'){const levels=await api('Locations');$('bin-to').replaceChildren(new Option(t('Unassigned'),''));levels.forEach(l=>$('bin-to').add(new Option(l.code+' · '+l.name,l.id)));$('bin-to').value=kind==='Move'?(tr.dataset.locationId||''):'';summarize();}
  if(kind==='History'){const history=await api('History/'+tr.dataset.id);const table=document.createElement('table');table.className='kt-table kt-table-border';const head=table.createTHead().insertRow();['From','To','Reason','Remark'].forEach(k=>{const th=document.createElement('th');th.textContent=t(k);head.append(th);});const body=table.createTBody();history.forEach(m=>{const r=body.insertRow();[m.fromLocation||t('Unassigned'),m.toLocation||t('Unassigned'),m.movedAt+' / '+(m.movedBy||'')+' / '+m.reason,m.remark||''].forEach(v=>r.insertCell().textContent=v);});$('bin-history').replaceChildren(table);}
  modal().show();
 }
 function guard(fn){return async()=>{try{await fn();}catch(e){$('bin-error').textContent=e.message;}};}
 $('bin-create').onclick=guard(()=>open('Create',null));document.querySelectorAll('[data-action]').forEach(b=>b.onclick=guard(()=>open(b.dataset.action,b.closest('tr'))));$('bin-to').onchange=summarize;
 $('bin-submit').onclick=async()=>{if(action!=='Edit'&&action!=='Create'&&!$('bin-reason').value.trim()){$('bin-reason').focus();return;} $('bin-submit').disabled=true;try{const data=action==='Create'?{binName:$('bin-name').value||null,currentWarehouseLocationId:Number($('bin-to').value)||null}:{version:row.dataset.version,binName:$('bin-name').value||null,toWarehouseLocationId:Number($('bin-to').value)||null,reason:$('bin-reason').value,remark:$('bin-remark').value};await api(action==='Create'?'Create':action+'/'+row.dataset.id,data);location.reload();}catch(e){$('bin-form-error').textContent=e.message;}finally{$('bin-submit').disabled=false;}};
})();
