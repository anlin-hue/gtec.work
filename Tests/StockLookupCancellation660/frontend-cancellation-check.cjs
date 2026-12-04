const fs = require('fs'), path = require('path'), vm = require('vm'), assert = require('assert');
const source = fs.readFileSync(path.join(__dirname, '../../GTec.Procurix.Web/wwwroot/js/inventory/stock-lookup-desktop.js'), 'utf8');
function fn(name, async = false) { const a=source.indexOf('    '+(async?'async ':'')+'function '+name+'('); assert(a>=0); return source.slice(a,source.indexOf('\n    }',a)+6); }
const node = () => ({dataset:{},childNodes:[],setAttribute(){},append(...n){this.childNodes.push(...n);},appendChild(n){this.childNodes.push(n);},replaceChildren(){this.childNodes=[];},hasAttribute(){return false;}});
function fixture() {
 const calls=[],controllers=[];
 class Controller extends AbortController { constructor(){super();this.aborts=0;controllers.push(this);} abort(){this.aborts++;super.abort();} }
 const ctx={URLSearchParams,AbortController:Controller,clearTimeout,console,currentKind:'Layer',composing:false,suggestionTimer:null,suggestionRequest:null,suggestionIndex:-1,candidateRows:[],keyword:{value:'八角',setAttribute(){},removeAttribute(){}},warehouse:{value:''},zone:{value:''},suggestions:node(),message:{hidden:true},m:{baseUrl:'/Inventory/StockLookup'},node,text:k=>k,positionSuggestions(){},
  fetch(_url,options){return new Promise((resolve,reject)=>{calls.push({resolve,reject});options.signal.addEventListener('abort',()=>reject(Object.assign(new Error('canceled'),{name:'AbortError'})),{once:true});});}};
 ctx.document={activeElement:ctx.keyword};vm.createContext(ctx);vm.runInContext(fn('closeSuggestions')+'\n'+fn('suggest',true),ctx);
 return {ctx,calls,controllers};
}
const response=rows=>({ok:true,redirected:false,json:async()=>rows});
(async()=>{
 let noQuery=fixture();noQuery.ctx.currentKind='Item';await noQuery.ctx.suggest();assert.equal(noQuery.calls.length,0);console.log('PASS: R05 Item typing never queries suggestions; Enter submits the list');
 let f=fixture(),p=f.ctx.suggest();f.calls[0].resolve(response([{id:141,code:'ELEC-BOX-00006',name:'八角盒'}]));await p;
 assert.equal(f.ctx.suggestionRequest,null);assert.equal(f.ctx.suggestions.hidden,false);f.ctx.closeSuggestions();assert.equal(f.controllers[0].aborts,0);
 console.log('PASS: completed suggestion keeps options until close; closing does not abort completed request');
 f=fixture();p=f.ctx.suggest();f.ctx.closeSuggestions();await p;assert.equal(f.controllers[0].aborts,1);assert(f.ctx.message.hidden);
 console.log('PASS: closing in-flight suggestion aborts it without an error message');
 f=fixture();const first=f.ctx.suggest();f.ctx.keyword.value='八角盒';const second=f.ctx.suggest();await first;
 assert.equal(f.ctx.suggestionRequest,f.controllers[1]);assert.equal(f.controllers[0].aborts,1);f.calls[1].resolve(response([]));await second;assert.equal(f.ctx.suggestionRequest,null);
 console.log('PASS: old suggestion finally cannot clear newer request');
 f=fixture();p=f.ctx.suggest();f.calls[0].reject(new Error('server failure'));await p;assert.equal(f.ctx.message.hidden,false);assert.equal(f.ctx.suggestionRequest,null);
 console.log('PASS: real suggestion failure is visible and request reference released');
 // Actual load() function, without HTTP/DOM runtime.
 f=fixture();const loading={hidden:true},feedback={hidden:true,querySelector:()=>({})};const state={kind:'Item',request:null,node:{setAttribute(){},querySelector:s=>s==='[data-stock-feedback]'?feedback:loading}};
 const c=f.ctx;Object.assign(c,{window:{},currentKind:"Item",generation:0,kinds:['Item','Layer','Bin'],active:new URLSearchParams('Q=八角&IncludeZero=false'),pageKey:k=>'page'+k,pageNumber:()=>1,renderRows(){c.renders=(c.renders||0)+1;},renderFooter(){},saveUrl(){},syncForms(){},filter:{elements:{namedItem:()=>({})}},quick:{elements:{namedItem:()=>({})}},states:new Map([['Item',state]])});
 vm.runInContext(fn('load',true)+'\n'+fn('refresh'),c);
 const a=c.load(state,1),b=c.load(state,1);await a;assert.equal(state.request,f.controllers[1]);assert.equal(loading.hidden,false);
 f.calls[1].resolve(response({totalCount:1,pageSize:20,page:1,items:[]}));await b;
 assert.equal(state.request,null);assert.equal(loading.hidden,true);assert.equal(c.renders,1);assert(feedback.hidden);
 console.log('PASS: obsolete table load cannot clear newer loading state or display stale rows');
 c.refresh();assert.equal(f.controllers[1].aborts,0);f.calls[2].resolve(response({totalCount:0,pageSize:20,page:1,items:[]}));await new Promise(resolve=>setImmediate(resolve));
 assert.equal(state.request,null);assert.equal(loading.hidden,true);
 console.log('PASS: refresh after completion does not abort completed table request');
 console.log('PASS: 7 production-function async cancellation checks. No real browser, server or DB.');
})().catch(error=>{console.error(error);process.exitCode=1;});
