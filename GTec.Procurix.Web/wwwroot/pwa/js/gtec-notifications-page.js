(function(){'use strict';
 function b64ToUint8(v){const p='='.repeat((4-v.length%4)%4);const s=(v+p).replace(/-/g,'+').replace(/_/g,'/');const raw=atob(s);return Uint8Array.from([...raw].map(c=>c.charCodeAt(0)));}
 function bufferToB64Url(buffer){if(!buffer)return '';const bytes=new Uint8Array(buffer);let binary='';for(const b of bytes)binary+=String.fromCharCode(b);return btoa(binary).replace(/\+/g,'-').replace(/\//g,'_').replace(/=+$/,'');}
 async function errorMessage(res,fallback){try{const data=await res.json();return data?.message||data?.detail||data?.title||fallback;}catch{try{const text=await res.text();return text||fallback;}catch{return fallback;}}}
 function applyBadgeCount(count){
    const n=Math.max(0,Number(count)||0);
    const badge=document.querySelector('[data-pwa-notification-badge]');
    if(badge){badge.textContent=n>99?'99+':String(n);badge.hidden=n===0;}
    const summary=document.querySelector('[data-pwa-home-notification-summary]');
    if(summary)summary.textContent=n===0?'目前沒有未讀通知':`有 ${n} 則未讀通知`;
 }
 async function refreshBadge(){try{const r=await fetch('/Pwa/Notifications/UnreadCount?ts='+Date.now(),{cache:'no-store',credentials:'same-origin',headers:{'Cache-Control':'no-cache'}});if(!r.ok)return;const d=await r.json();applyBadgeCount(d.count);}catch{}}

 let subscribePromise=null;
 async function subscribePush(){
  if(subscribePromise)return subscribePromise;
  subscribePromise=(async()=>{
   if(!('serviceWorker'in navigator)||!('PushManager'in window)||!('Notification'in window))throw new Error('此瀏覽器不支援 Web Push。');
   let permission=Notification.permission;
   if(permission!=='granted')permission=await Notification.requestPermission();
   if(permission!=='granted')throw new Error('通知權限未允許。');
   const keyRes=await fetch('/Pwa/Notifications/Push/PublicKey',{cache:'no-store',credentials:'same-origin'});
   if(!keyRes.ok)throw new Error(await errorMessage(keyRes,'無法取得 Web Push 公鑰。'));
   const {publicKey}=await keyRes.json();
   if(!publicKey)throw new Error('伺服器尚未設定 Web Push VAPID Key。');
   const reg=await navigator.serviceWorker.ready;
   let sub=await reg.pushManager.getSubscription();
   if(!sub)sub=await reg.pushManager.subscribe({userVisibleOnly:true,applicationServerKey:b64ToUint8(publicKey)});
   const p256dh=bufferToB64Url(sub.getKey('p256dh'));
   const auth=bufferToB64Url(sub.getKey('auth'));
   if(!sub.endpoint||!p256dh||!auth)throw new Error('瀏覽器已建立推播訂閱，但無法取得推播加密金鑰。');
   const res=await fetch('/Pwa/Notifications/Push/Subscribe',{method:'POST',headers:{'Content-Type':'application/json'},credentials:'same-origin',body:JSON.stringify({endpoint:sub.endpoint,p256dh,auth,deviceName:navigator.userAgentData?.platform||navigator.platform||'PWA Device'})});
   if(!res.ok)throw new Error(await errorMessage(res,'無法儲存推播訂閱。'));
   return sub;
  })();
  try{return await subscribePromise;}finally{subscribePromise=null;}
 }

 async function currentSubscription(){
  if(!('serviceWorker'in navigator)||!('PushManager'in window))return null;
  try{const reg=await navigator.serviceWorker.ready;return await reg.pushManager.getSubscription();}catch{return null;}
 }

 // 每次已登入的 PWA 載入時，只在使用者已經授權通知的前提下同步目前裝置。
 // 不會主動跳權限詢問；用途是處理 iOS/Android endpoint 更新、重新登入或切換帳號。
 async function syncAuthenticatedSubscription(){
  if(!('Notification'in window)||Notification.permission!=='granted')return;
  try{await subscribePush();}catch(e){console.warn('[GTec Hub] Push subscription sync skipped:',e?.message||e);}
 }

 function antiforgeryFrom(form){return form?.querySelector('input[name="__RequestVerificationToken"]')?.value||document.querySelector('input[name="__RequestVerificationToken"]')?.value||'';}
 async function unsubscribeCurrentDevice(token){
  const sub=await currentSubscription();
  if(!sub)return true;
  try{
   await fetch('/Pwa/Notifications/Push/Unsubscribe',{method:'POST',headers:{'Content-Type':'application/json','RequestVerificationToken':token||''},credentials:'same-origin',keepalive:true,body:JSON.stringify({endpoint:sub.endpoint})});
  }catch(e){console.warn('[GTec Hub] Unable to deactivate push endpoint before logout:',e?.message||e);}
  try{await sub.unsubscribe();}catch(e){console.warn('[GTec Hub] Browser push unsubscribe failed:',e?.message||e);}
  return true;
 }

 function bindPwaLogout(){
  document.querySelectorAll('form[data-pwa-logout-form]').forEach(form=>{
   if(form.dataset.pwaLogoutBound==='true')return;
   form.dataset.pwaLogoutBound='true';
   form.addEventListener('submit',async e=>{
    if(form.dataset.pwaLogoutSubmitting==='true')return;
    e.preventDefault();
    form.dataset.pwaLogoutSubmitting='true';
    const button=form.querySelector('button[type="submit"]');
    if(button)button.disabled=true;
    try{await unsubscribeCurrentDevice(antiforgeryFrom(form));}
    finally{HTMLFormElement.prototype.submit.call(form);}
   });
  });
 }

 async function postNotificationAction(url,token){
  const res=await fetch(url,{method:'POST',credentials:'same-origin',cache:'no-store',headers:{'Accept':'application/json','RequestVerificationToken':token,'X-Requested-With':'XMLHttpRequest'}});
  if(!res.ok)throw new Error(await errorMessage(res,'通知操作失敗。'));
  return await res.json();
 }
 function tokenForNotifications(){return document.querySelector('#pwa-notifications-antiforgery input[name="__RequestVerificationToken"]')?.value||'';}
 function setCardRead(card){
  if(!card)return;
  card.classList.remove('bg-primary/5');
  const badge=card.querySelector('[data-pwa-read-badge]');
  if(badge){badge.textContent='已讀';badge.className='kt-badge kt-badge-sm kt-badge-outline kt-badge-secondary';}
  card.querySelector('[data-pwa-mark-read-menu-item]')?.remove();
 }
 async function markOneRead(id,card){
  const data=await postNotificationAction('/Pwa/Notifications/MarkRead/'+encodeURIComponent(id),tokenForNotifications());
  setCardRead(card);
  if(Number.isFinite(Number(data.unreadCount)))applyBadgeCount(data.unreadCount);else await refreshBadge();
  return data;
 }
 async function markAllRead(){
  const button=document.querySelector('[data-pwa-mark-all-read]');
  if(!button)return;
  button.disabled=true;
  try{
   const data=await postNotificationAction('/Pwa/Notifications/ReadAll',tokenForNotifications());
   document.querySelectorAll('[data-pwa-notification-card]').forEach(setCardRead);
   applyBadgeCount(Number(data.unreadCount)||0);
   const params=new URLSearchParams(location.search);
   if(params.get('tab')==='unread')location.reload();
  }catch(e){alert(e.message||'無法將通知全部標示為已讀。');}
  finally{button.disabled=false;}
 }
 async function hideOne(id,card){
  const data=await postNotificationAction('/Pwa/Notifications/Hide/'+encodeURIComponent(id),tokenForNotifications());
  card?.remove();
  if(Number.isFinite(Number(data.unreadCount)))applyBadgeCount(data.unreadCount);else await refreshBadge();
  if(!document.querySelector('[data-pwa-notification-card]'))location.reload();
 }
 async function hideAll(){
  const button=document.querySelector('[data-pwa-hide-all]');
  if(!button)return;
  button.disabled=true;
  try{
   const data=await postNotificationAction('/Pwa/Notifications/HideAll',tokenForNotifications());
   applyBadgeCount(Number(data.unreadCount)||0);
   location.reload();
  }catch(e){alert(e.message||'無法隱藏通知。');}
  finally{button.disabled=false;}
 }
 function bindNotificationPage(){
  document.querySelector('[data-pwa-mark-all-read]')?.addEventListener('click',markAllRead);
  document.querySelector('[data-pwa-hide-all]')?.addEventListener('click',hideAll);
  document.querySelectorAll('[data-pwa-notification-item]').forEach(item=>item.addEventListener('click',async()=>{
   const id=item.dataset.recipientId;const fallback=item.dataset.targetUrl||'/Pwa/Notifications';const card=item.closest('[data-pwa-notification-card]');
   if(!id){location.assign(fallback);return;}
   try{const d=await markOneRead(id,card);location.assign(d.targetUrl||fallback);return;}catch{}
   location.assign(fallback);
  }));
  document.querySelectorAll('[data-pwa-mark-read]').forEach(button=>button.addEventListener('click',async e=>{
   e.preventDefault();e.stopPropagation();
   const id=button.dataset.pwaMarkRead;const card=button.closest('[data-pwa-notification-card]');
   if(!id)return;
   button.disabled=true;
   try{await markOneRead(id,card);}catch(err){alert(err.message||'無法標示已讀。');}finally{button.disabled=false;}
  }));
  document.querySelectorAll('[data-pwa-hide-notification]').forEach(button=>button.addEventListener('click',async e=>{
   e.preventDefault();e.stopPropagation();
   const id=button.dataset.pwaHideNotification;const card=button.closest('[data-pwa-notification-card]');
   if(!id)return;
   button.disabled=true;
   try{await hideOne(id,card);}catch(err){alert(err.message||'無法隱藏通知。');}finally{button.disabled=false;}
  }));
 }

 function bindGlobalBadgeRefresh(){
  window.addEventListener('pageshow',()=>refreshBadge());
  window.addEventListener('focus',()=>refreshBadge());
  document.addEventListener('visibilitychange',()=>{if(document.visibilityState==='visible')refreshBadge();});
  navigator.serviceWorker?.addEventListener?.('message',event=>{if(event.data?.type==='gtec-notification-changed'||event.data?.type==='gtec-notification-received')refreshBadge();});
 }
 document.addEventListener('DOMContentLoaded',()=>{
  document.querySelector('[data-pwa-notification-tool]')?.addEventListener('click',()=>location.href='/Pwa/Notifications');
  refreshBadge();
  bindNotificationPage();
  bindGlobalBadgeRefresh();
  bindPwaLogout();
  syncAuthenticatedSubscription();
 });
 window.GTecPwaNotifications={refreshBadge,applyBadgeCount,subscribePush,currentSubscription,unsubscribeCurrentDevice,syncAuthenticatedSubscription};
})();
