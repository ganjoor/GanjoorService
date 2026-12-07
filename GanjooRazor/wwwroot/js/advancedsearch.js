(function () {
    'use strict';
    const form = document.querySelector('#searchform, #searchhorm');
    const author = form?.querySelector('select[name="author"]');
    const mainQuery = form?.querySelector('input[name="s"]');
    if (!author || !mainQuery || !window.HTMLDialogElement) return;
    const cat = form.querySelector('select[name="cat"]');
    const pagePath = location.pathname.replace(/\/$/, '').toLowerCase();
    const onSearch = pagePath === '/search';
    const onHome = pagePath === '' || pagePath === '/index';
    const query = new URLSearchParams(onSearch ? location.search : '');
    const original = new URLSearchParams();
    const originalAuthor = onHome ? null : onSearch ? query.get('author') : author.value;
    const originalCat = onHome ? null : onSearch ? query.get('cat') : cat?.value;
    if (Number(originalAuthor)) original.append('author', originalAuthor);
    if (Number(originalAuthor) && Number(originalCat)) original.append('cat', originalCat);
    for (const key of ['i','e','ic','ec']) for (const value of query.getAll(key)) original.append(key,value);
    const initialType = Number(query.get('t') ?? 7);
    if (Number.isInteger(initialType) && initialType >= 1 && initialType < 7) original.set('t', initialType);
    const make = (tag, text, parent) => { const el = document.createElement(tag); if (text) el.textContent = text; if (parent) parent.append(el); return el; };
    const button = (text, parent, action) => { const el = make('button',text,parent); el.type='button'; el.onclick=action; return el; };
    const link = (text,parent,action) => { const el=make('a',text,parent); el.href='#'; el.onclick=e=>{e.preventDefault();action();};return el; };
    const poets = Array.from(author.options).filter(o=>Number(o.value)>0).map(o=>({kind:'poet',id:Number(o.value),name:o.textContent.trim(),key:'p'+o.value,kids:null}));
    if (!poets.length) return;
    const byId = new Map(poets.map(p=>[p.id,p]));
    const norm = s => String(s).replace(/[يى]/g,'ی').replace(/ك/g,'ک').replace(/[۰-۹]/g,c=>String('۰۱۲۳۴۵۶۷۸۹'.indexOf(c))).replace(/[٠-٩]/g,c=>String('٠١٢٣٤٥٦٧٨٩'.indexOf(c))).replace(/[\s\u200c\u064b-\u065f]/g,'').toLowerCase();
    let facets = null, selectedCenturies = new Set(), selectedRegions = new Set();
    let applied = new URLSearchParams(original), saved = null, draft = null, groups = null, expanded = new Set(), busy = false, generation = 0, pending = null;
    const summary = make('div','',form); summary.className='advanced-search-summary';
    make('span','دامنهٔ جستجو: ',summary);
    const trigger = link('همه',summary,open); trigger.className='advanced-search-trigger'; trigger.setAttribute('aria-haspopup','dialog');
    form.insertBefore(summary,form.querySelector('input[type=submit]'));
    author.remove(); if(cat)cat.remove();
    const dialog=make('dialog','',document.body);dialog.className='advanced-search-dialog';dialog.dir='rtl';
    const layout=make('div','',dialog);layout.className='advanced-search-tree-layout';
    const header=make('div','',layout);header.className='advanced-search-tree-bar';
    const title=make('h2','جستجوی پیشرفته',header);title.id='advanced-search-title';dialog.setAttribute('aria-labelledby',title.id);
    const close=button('×',header,()=>dialog.close());close.className='advanced-search-close';close.setAttribute('aria-label','بستن');
    const term=make('input','',layout);term.type='search';term.className='advanced-search-term';term.placeholder='عبارت مورد جستجو';term.setAttribute('aria-label',term.placeholder);term.autocomplete='on';
    const draftSummary=make('div','',layout);draftSummary.className='advanced-search-draft-summary';
    make('span','دامنهٔ جستجو: ',draftSummary);
    const draftScope=make('span','',draftSummary);draftScope.setAttribute('aria-live','polite');
    const facetPanel=make('div','',layout);facetPanel.className='advanced-search-facets';
    const filter=make('input','',layout);filter.type='search';filter.className='advanced-search-filter';filter.placeholder='یافتن سخنور…';filter.setAttribute('aria-label',filter.placeholder);
    const tools=make('div','',layout);tools.className='advanced-search-tree-bar';
    const all=link('همه',tools,()=>setAll(true));const none=link('هیچ‌کدام',tools,()=>setAll(false));
    const count=make('span','',tools);count.className='advanced-search-count';count.setAttribute('role','status');
    const tree=make('div','',layout);tree.className='advanced-search-tree';
    const error=make('div','',layout);error.className='advanced-search-error';error.setAttribute('role','status');error.hidden=true;
    const types=make('div','',layout);types.className='advanced-search-types';types.setAttribute('role','group');types.setAttribute('aria-label','گونهٔ متن');
    make('span','گونهٔ متن:',types);
    const typeOptions=[[1,'شعر سنتی'],[2,'نثر'],[4,'شعر نیمایی و آزاد']].map(([bit,name])=>{const label=make('label','',types);const cb=make('input','',label);cb.type='checkbox';make('span',name,label);cb.onchange=()=>updateApply();return {bit,name,cb};});
    const typeMask=()=>typeOptions.reduce((mask,o)=>mask|(o.cb.checked?o.bit:0),0);
    function updateApply(){updateDraftScope();apply.disabled=!term.value.trim()||busy||!draft||!typeMask()||!poets.some(p=>state(p)>0);}
    const footer=make('div','',layout);footer.className='advanced-search-footer';
    button('انصراف',footer,()=>dialog.close());const apply=button('جستجو',footer,()=>{if(apply.disabled)return;applied=serialize();if(typeMask()!==7)applied.set('t',typeMask());saved=new Map(draft);mainQuery.value=term.value;mainQuery.dispatchEvent(new Event('input',{bubbles:true}));sync();dialog.close();form.requestSubmit(form.querySelector('input[type=submit]'));});
    apply.className='advanced-search-submit';
    term.oninput=updateApply;
    term.addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.isComposing){e.preventDefault();apply.click();}});
    const request=async args=>{const url=new URL('/search',location.origin);url.searchParams.set('handler','SearchTree');for(const [k,v] of Object.entries(args))url.searchParams.set(k,v);const r=await fetch(url);if(!r.ok)throw Error('HTTP '+r.status);return r.json();};
    function sync(){form.querySelectorAll('[data-advanced-search]').forEach(n=>n.remove());for(const [k,v] of applied){const input=make('input','',form);input.type='hidden';input.name=k;input.value=v;input.dataset.advancedSearch='1';}const a=Number(applied.get('author'));const c=Number(applied.get('cat'));const i=applied.getAll('i'),e=applied.getAll('e');const partial=applied.has('ic')||applied.has('ec');trigger.textContent=partial?'بخشی از آثار':a?(byId.get(a)?.name||'سخنور')+(c?'، '+(findCat(c)?.name||Array.from(cat?.options||[]).find(o=>Number(o.value)===c)?.textContent||'بخش برگزیده'):''):i.length?i.length.toLocaleString('fa-IR')+' سخنور':e.length?'همه به‌جز '+e.length.toLocaleString('fa-IR')+' سخنور':'همه';const mask=Number(applied.get('t')||7);if(mask!==7){const names=typeOptions.filter(o=>mask&o.bit).map(o=>o.name).join(' و ');trigger.textContent=trigger.textContent==='همه'?names:trigger.textContent+'، '+names;}}
    function findCat(id){for(const p of poets){const n=p.nodes?.get(id);if(n)return n;}return null;}
    function leaves(n){return n.kids ? n.kids.flatMap(leaves) : [n];}
    function state(n){const l=leaves(n);const yes=l.filter(x=>draft.get(x.key)).length;return yes===0?0:yes===l.length?2:1;}
    function setNode(n,on){for(const l of leaves(n))draft.set(l.key,on);}
    function matchesFacets(p){return (!selectedCenturies.size||p.centuryIds.some(id=>selectedCenturies.has(id)))&&(!selectedRegions.size||selectedRegions.has(p.regionId));}
    function setAll(on){if(busy||!draft)return;poets.forEach(p=>setNode(p,on&&matchesFacets(p)));render();}
    function applyFacets(){poets.forEach(p=>setNode(p,matchesFacets(p)));render();tree.scrollTop=0;}
    let regionComboOpen=false;
    function renderFacets(){
        const focused=document.activeElement?.dataset.facetKey;
        const oldScroll=facetPanel.querySelector('.advanced-search-region-options')?.scrollTop||0;
        facetPanel.replaceChildren();if(!facets||!draft||busy)return;
        function heading(label,selection){
            const h=make('div','',facetPanel);h.className='advanced-search-facet-heading';
            make('span',label,h);const clear=link('پاک کردن انتخاب',h,()=>{selection.clear();applyFacets();});clear.hidden=!selection.size;
        }
        function option(item,host,selection,isCentury){
            const label=make('label','',host);label.className='advanced-search-facet-option';
            const cb=make('input','',label);cb.type='checkbox';cb.checked=selection.has(item.id);
            cb.dataset.facetKey=(isCentury?'century-':'region-')+item.id;
            const available=poets.some(p=>isCentury?p.centuryIds.includes(item.id)&&(!selectedRegions.size||selectedRegions.has(p.regionId)):p.regionId===item.id&&(!selectedCenturies.size||p.centuryIds.some(id=>selectedCenturies.has(id))));
            label.classList.toggle('facet-empty',!available&&!cb.checked);
            make('span',isCentury?(item.order+2).toLocaleString('fa-IR'):item.name,label);label.title=item.name;
            cb.onchange=()=>{if(cb.checked)selection.add(item.id);else selection.delete(item.id);applyFacets();};
        }
        heading('قرن',selectedCenturies);
        const centuries=make('div','',facetPanel);centuries.className='advanced-search-century-options';centuries.setAttribute('role','group');centuries.setAttribute('aria-label','قرن');
        facets.centuries.forEach(item=>option(item,centuries,selectedCenturies,true));
        heading('ناحیهٔ جغرافیایی زادگاه',selectedRegions);
        const combo=make('div','',facetPanel);combo.className='advanced-search-region-combo';
        const names=facets.regions.filter(r=>selectedRegions.has(r.id)).map(r=>r.name);
        const toggle=button('',combo,()=>{regionComboOpen=!regionComboOpen;renderFacets();});toggle.className='advanced-search-region-toggle';toggle.dataset.facetKey='region-toggle';
        make('span',names.length?names.join('، '):'همهٔ نواحی',toggle);make('span','▾',toggle);
        toggle.setAttribute('aria-expanded',String(regionComboOpen));toggle.setAttribute('aria-controls','advanced-search-region-options');
        const options=make('div','',combo);options.id='advanced-search-region-options';options.className='advanced-search-region-options';options.hidden=!regionComboOpen;options.setAttribute('role','group');options.setAttribute('aria-label','ناحیهٔ جغرافیایی زادگاه');
        facets.regions.forEach(item=>option(item,options,selectedRegions,false));
        if(!facets.regions.length)make('span','ناحیه‌ای یافت نشد.',options);
        options.scrollTop=oldScroll;
        if(focused)Array.from(facetPanel.querySelectorAll('[data-facet-key]')).find(el=>el.dataset.facetKey===focused)?.focus({preventScroll:true});
    }
    dialog.addEventListener('click',e=>{if(regionComboOpen&&!e.target.closest('.advanced-search-region-combo')&&!e.target.closest('.advanced-search-facets')){regionComboOpen=false;renderFacets();}});
    dialog.addEventListener('keydown',e=>{if(e.key==='Escape'&&regionComboOpen){e.preventDefault();e.stopPropagation();regionComboOpen=false;renderFacets();facetPanel.querySelector('.advanced-search-region-toggle')?.focus();}});
    async function loadGroups(){
        if(facets)return;
        const data=await request({});
        const metadata=new Map(data.poets.map(p=>[p.id,p]));
        for(const p of poets){const m=metadata.get(p.id);p.centuryIds=m?.centuryIds||[];p.regionId=m?.regionId??null;}
        data.regions=data.regions.filter(r=>poets.some(p=>p.regionId===r.id));
        facets=data;groups=[{kids:poets}];
    }
    async function loadPoet(p){if(p.kids)return;const rows=await request({poetId:p.id});const nodes=new Map(rows.map(r=>[r.id,{kind:'cat',id:r.id,key:'c'+r.id,name:r.title,kids:[],direct:r.hasDirectPoems,parentId:r.parentId}]));const roots=[];for(const n of nodes.values()){const parent=nodes.get(n.parentId);if(parent)parent.kids.push(n);else roots.push(n);}if(roots.length!==1)throw Error('Invalid category tree');const root=roots[0];function finish(n){n.kids.forEach(finish);if(n.kids.length&&n.direct)n.kids.unshift({kind:'direct',id:n.id,key:'d'+n.id,name:'آثار مستقیم این بخش',kids:null});if(!n.kids.length)n.kids=null;}finish(root);p.nodes=nodes;p.root=root;p.kids=root.kids||[{kind:'direct',id:root.id,key:'d'+root.id,name:'آثار این سخنور',kids:null}];}
    function categoryMatches(leaf,rule,p){if(rule<0)return !!p.nodes&&leaf.id===-rule&&(leaf.kind==='direct'||leaf.kind==='cat');let n=p.nodes?.get(leaf.id);while(n){if(n.id===rule)return true;n=p.nodes.get(n.parentId);}return false;}
    async function initialize(){await loadGroups();const a=Number(applied.get('author')),c=Number(applied.get('cat'));const i=applied.getAll('i').map(Number),e=applied.getAll('e').map(Number),ic=applied.getAll('ic').map(Number),ec=applied.getAll('ec').map(Number);// An unrestricted main search starts with an empty scope in the dialog.
        // Explicit poet/category restrictions retain their existing selection semantics.
        if(onHome||(!a&&!c&&!i.length&&!e.length&&!ic.length&&!ec.length)){
            return new Map(poets.flatMap(p=>leaves(p).map(l=>[l.key,false])));
        }
        const affected=new Set(c&&a?[a]:[]);for(const id of new Set([...ic,...ec].map(Math.abs))){const data=await request({categoryId:id});if(!byId.has(data.poet?.id))throw Error('Unknown poet');affected.add(data.poet.id);}for(const id of affected){const p=byId.get(id);if(!p)throw Error('Unknown poet');await loadPoet(p);expanded.add(p.key);}const result=new Map();for(const p of poets){for(const l of leaves(p)){const inc=(!i.length&&!ic.length)||i.includes(p.id)||ic.some(r=>categoryMatches(l,r,p));const exc=e.includes(p.id)||ec.some(r=>categoryMatches(l,r,p));result.set(l.key,inc&&!exc&&(!a||a===p.id)&&(!c||!p.nodes?.has(c)||categoryMatches(l,c,p)));}}return result;}
    async function open(){if(dialog.open)return;const token=++generation;busy=true;draft=null;selectedCenturies.clear();selectedRegions.clear();regionComboOpen=false;error.hidden=true;filter.value='';term.value=mainQuery.value;const mask=Number(applied.get('t')||7);typeOptions.forEach(o=>o.cb.checked=!!(mask&o.bit));dialog.showModal();close.focus();render();try{if(pending)await pending;if(token!==generation||!dialog.open)return;if(!saved){pending=initialize().then(value=>{saved=value;});try{await pending;}finally{pending=null;}}if(token!==generation||!dialog.open)return;draft=new Map(saved);busy=false;const target=prepareInitialScroll();render();scrollToInitialPoet(target);}catch(_){if(token!==generation)return;busy=false;error.textContent='دریافت دامنهٔ جستجو ناموفق بود. پنجره را ببندید و دوباره تلاش کنید.';error.hidden=false;render();}}
    // Reveal the first selected poet in display order, without moving the page.
    function prepareInitialScroll(){
        if(!draft||poets.every(p=>state(p)===2))return null;
        for(const group of groups){
            const poet=group.kids.find(p=>state(p)>0);
            if(!poet)continue;
            
            function revealPartial(n){
                if(state(n)!==1||!n.kids)return;
                expanded.add(n.key);
                n.kids.forEach(revealPartial);
            }
            revealPartial(poet);
            return poet.key;
        }
        return null;
    }
    function scrollToInitialPoet(key){
        tree.scrollTop=0;
        if(!key)return;
        const row=Array.from(tree.querySelectorAll('[data-search-node-key]')).find(el=>el.dataset.searchNodeKey===key);
        if(row)tree.scrollTop=Math.max(0,row.getBoundingClientRect().top-tree.getBoundingClientRect().top+tree.scrollTop-tree.clientTop-4);
    }
    async function expand(n){if(expanded.has(n.key)){expanded.delete(n.key);render();return;}if(n.kind==='poet'&&!n.kids){const token=generation;const selected=draft.get(n.key);const savedSelected=saved.get(n.key);busy=true;error.hidden=true;render();try{pending=loadPoet(n).then(()=>{for(const l of leaves(n))saved.set(l.key,savedSelected);saved.delete(n.key);});try{await pending;}finally{pending=null;}if(token!==generation||!dialog.open)return;for(const l of leaves(n))draft.set(l.key,selected);draft.delete(n.key);}catch(_){if(token!==generation||!dialog.open)return;error.textContent='دریافت بخش‌های سخنور ناموفق بود. دوباره تلاش کنید.';error.hidden=false;busy=false;render();return;}busy=false;}expanded.add(n.key);render();}
    function render(){const scroll=tree.scrollTop;tree.replaceChildren();renderFacets();filter.disabled=busy;all.setAttribute('aria-disabled',String(busy));none.setAttribute('aria-disabled',String(busy));typeOptions.forEach(o=>o.cb.disabled=busy||!draft);updateApply();if(busy){make('div','در حال دریافت اطلاعات…',tree);return;}if(!draft)return;const q=norm(filter.value);const matches=n=>norm(n.name).includes(q)||(n.kind==='group'&&norm(n.search||'').includes(q))||(n.kind==='group'&&n.kids.some(matches));function add(n,host,ancestor=false){if(q&&!ancestor&&!matches(n))return;const row=make('div','',host);row.className='advanced-search-node';row.dataset.searchNodeKey=n.key;const canExpand=n.kind==='poet'||!!n.kids;const isOpen=expanded.has(n.key)||(!!q&&n.kind==='group');if(canExpand){const arrow=button(isOpen?'▾':'◂',row,()=>expand(n));arrow.className='advanced-search-arrow';arrow.setAttribute('aria-expanded',String(isOpen));arrow.setAttribute('aria-label','باز و بسته کردن '+n.name);}else make('span','',row).className='advanced-search-arrow';const label=make('label','',row);const cb=make('input','',label);cb.type='checkbox';const st=state(n);cb.checked=st===2;cb.indeterminate=st===1;cb.onchange=()=>{setNode(n,cb.checked);render();};make('span',n.name,label);if(n.kind==='group')row.classList.add('advanced-search-group');if(n.kids&&isOpen){const branch=make('div','',host);branch.className='advanced-search-branch';n.kids.forEach(k=>add(k,branch,ancestor||!!q&&(n.kind==='poet'||norm(n.name).includes(q)||n.kind==='group'&&norm(n.search||'').includes(q))));}}poets.filter(matchesFacets).forEach(p=>add(p,tree));if(!tree.childElementCount)make('div','نتیجه‌ای یافت نشد.',tree);count.textContent=poets.filter(p=>state(p)>0).length.toLocaleString('fa-IR')+' از '+poets.length.toLocaleString('fa-IR')+' سخنور';tree.scrollTop=scroll;}
    function updateDraftScope(){
        if(!draft){draftScope.textContent=trigger.textContent;return;}
        const full=poets.filter(p=>state(p)===2), partial=poets.filter(p=>state(p)===1);
        const names=[];
        function collect(n,wanted,out,path=[]){
            const st=state(n), next=[...path,n.name];
            if(st===wanted){out.push(next.join(' / '));return;}
            if(st===1)n.kids?.forEach(k=>collect(k,wanted,out,next));
        }
        if(full.length===poets.length)names.push('همه');
        else if(!full.length&&!partial.length)names.push('هیچ‌کدام');
        else {
            const rules=serialize();
            const excluded=rules.has('e')||rules.has('ec');
            const wanted=excluded?0:2;
            const entries=[];
            for(const p of poets){
                const st=state(p);
                if(st===wanted)entries.push(p.name);
                else if(st===1){const cats=[];p.kids.forEach(k=>collect(k,wanted,cats));entries.push(p.name+' ('+cats.join('، ')+')');}
            }
            names.push((excluded?'همه به‌جز ':'')+entries.join('، '));
        }
        const mask=typeMask();
        if(mask!==7){const types=typeOptions.filter(o=>mask&o.bit).map(o=>o.name).join(' و ')||'هیچ گونهٔ متن';if(names[0]==='همه')names[0]=types;else names.push(types);}
        const value=names.join('؛ ');
        if(draftScope.textContent!==value)draftScope.textContent=value;
    }
    function serialize(){const full=poets.filter(p=>state(p)===2),partial=poets.filter(p=>state(p)===1);if(full.length===poets.length)return new URLSearchParams();if(full.length===1&&!partial.length)return new URLSearchParams([['author',full[0].id]]);function collect(n,wanted,out){const st=state(n);if(st===wanted){out.push([n.kind==='poet'?(wanted===2?'i':'e'):(wanted===2?'ic':'ec'),n.kind==='direct'?-n.id:n.id]);return;}if(st===1)n.kids?.forEach(k=>collect(k,wanted,out));}const inc=[],exc=[];poets.forEach(p=>{collect(p,2,inc);collect(p,0,exc);});if(!full.length&&partial.length===1&&inc.length===1&&inc[0][0]==='ic'&&inc[0][1]>0)return new URLSearchParams([['author',partial[0].id],['cat',inc[0][1]]]);const a=new URLSearchParams(inc),b=new URLSearchParams(exc);return a.toString().length<=b.toString().length?a:b;}
    filter.oninput=render;dialog.addEventListener('close',()=>{++generation;trigger.focus({preventScroll:true});});let outside=false;const isOutside=e=>{const r=dialog.getBoundingClientRect();return e.target===dialog&&(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom);};dialog.addEventListener('pointerdown',e=>outside=isOutside(e));dialog.addEventListener('click',e=>{if(outside&&isOutside(e))dialog.close();outside=false;});sync();
})();
