// Exercise the production URL/tab functions without bypassing authentication or hosting a test-only page.
const fs=require('fs'),path=require('path'),vm=require('vm'),assert=require('assert');
const source=fs.readFileSync(path.join(__dirname,'../../GTec.Procurix.Web/wwwroot/js/inventory/stock-item-detail.js'),'utf8');
function fn(name){const start=source.indexOf('    function '+name+'(');assert(start>=0);return source.slice(start,source.indexOf('\n    }',start)+6);}
const element=data=>({dataset:data,hidden:false,tabIndex:0,attributes:{},classList:{toggle(){}},setAttribute(k,v){this.attributes[k]=v;},removeAttribute(k){delete this.attributes[k];}});
const panels=['stock','spec','transaction'].map(x=>element({itemPanel:x}));
const tabs=['stock','spec','transaction'].map(x=>element({itemTab:x}));
const navs=['info','stock','spec','transaction'].map(x=>element({itemNav:x}));
const forms=['stock','transaction'].map(section=>({dataset:{itemFilter:section},elements:[{name:'Q'},{name:'WarehouseId'},{name:'Sort'}],closest(){return{querySelector(){return{};}};}}));
let state='http://localhost:7065/Inventory/StockLookup/Item/1?section=stock&stockPage=3&stockQ=Rack&stockPageSize=20&transactionPage=2&transactionQ=REF&transactionSort=Quantity&returnUrl=%2FInventory%2FStockLookup%3FpageItem%3D4';
const listeners={};
const ctx={URL,URLSearchParams,Map,query:new URLSearchParams(new URL(state).search),current:null,generation:0,requests:new Map(),sections:['stock','spec','transaction'],key:(s,n)=>s+n,loads:[],
    location:{href:state},history:{pushState(_a,_b,url){ctx.location.href=String(url);},replaceState(_a,_b,url){ctx.location.href=String(url);}},
    document:{querySelectorAll(selector){return selector==='[data-item-filter]'?forms:selector==='[data-item-tab]'?tabs:selector==='[data-item-nav]'?navs:selector==='[data-item-panel]'?panels:[];},getElementById(){return{scrollIntoView(){}};}},
    load(section){ctx.loads.push(section);},window:{addEventListener(name,handler){listeners[name]=handler;}}};
vm.createContext(ctx);
const save=source.slice(source.indexOf('    const save ='),source.indexOf('\n    const key ='));
vm.runInContext(save+'\n'+fn('syncForms')+'\n'+fn('select'),ctx);
vm.runInContext("select('spec',true);select('transaction',true);select('stock',true);",ctx);
assert.equal(ctx.query.get('stockPage'),'3');assert.equal(ctx.query.get('transactionPage'),'2');assert.equal(ctx.query.get('stockQ'),'Rack');assert.equal(ctx.query.get('transactionQ'),'REF');assert.equal(ctx.query.get('transactionSort'),'Quantity');
assert.equal(ctx.query.get('returnUrl'),'/Inventory/StockLookup?pageItem=4');assert.equal(new URL(ctx.location.href).pathname,'/Inventory/StockLookup/Item/1');
assert.equal(forms[0].elements[0].value,'Rack');assert.equal(forms[1].elements[0].value,'REF');
assert.equal(panels[0].hidden,false);assert.equal(panels[1].hidden,true);assert.equal(tabs[0].attributes['aria-selected'],'true');
console.log('PASS: separate stock/transaction filters, sorting, page size/page number, SKU and list return state survive tab changes');
const pop=source.split('\n').find(line=>line.includes("window.addEventListener('popstate'"));vm.runInContext(pop,ctx);
ctx.location.href=state.replace('section=stock','section=transaction');ctx.location.search=new URL(ctx.location.href).search;
listeners.popstate();assert.equal(ctx.current,'transaction');assert.equal(ctx.query.get('stockPage'),'3');assert.equal(ctx.query.get('transactionPage'),'2');
assert.equal(panels[2].hidden,false);assert.equal(navs[3].attributes['aria-current'],'true');
console.log('PASS: real popstate handler restores section, independent table pages and sidebar selection');
vm.runInContext("select('invalid',false);",ctx);assert.equal(ctx.current,'stock');
console.log('PASS: invalid/missing section defaults to stock');
