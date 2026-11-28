const __vite__mapDeps=(i,m=__vite__mapDeps,d=(m.f||(m.f=["assets/locations-3d-B2FPF1Em.js","assets/view-SnbrYPhI.js","assets/viewport-5CQaWvPj.js","assets/format-CpI2snC7.js","assets/html-Bb3M8mZK.js","assets/quality-BEWu-ReP.js","assets/layout-DHGXg1Sn.js","assets/main-sBGLa-Az.js","assets/rolldown-runtime-XKyaHtl9.js","assets/store-WfY88yeu.js","assets/rack-types-C1DcZLEp.js","assets/action-modal-DRvZOqmk.js","assets/editor-viewport-g3mE3UJG.js"])))=>i.map(i=>d[i]);
import{t as e}from"./store-WfY88yeu.js";import{c as t,d as n,l as r}from"./main-sBGLa-Az.js";import{n as i}from"./html-Bb3M8mZK.js";import{t as a}from"./action-modal-DRvZOqmk.js";function o(e,t,n,r=null,a=``,o=null){let s=o!=null&&o>1+1e-9,c=o!=null&&o>=1-1e-9,l=t?`Blocată`:s?`Peste capacitate`:c?`Plină`:e.length?`Ocupată`:`Liberă`,u=t||s?`is-danger`:c?`is-warning`:e.length?`is-accent`:``,d=i`<p class="rack-status">
    <strong class="status-chip ${u}"><span class="statusbar-dot" aria-hidden="true"></span>${l}</strong>
    ${n?i`<span>${n}</span>`:``}
  </p>
  ${a?i`<p class="rack-fill-text">${a}</p>`:``}`;if(e.length===0)return i`${d}<p class="text-body-secondary">Niciun produs în raft.</p>`;let f=e=>i`<span class="${e.state===`expired`?`text-danger`:e.state===`soon`?`text-warning`:``}">${e.title} · ${e.quantity}${e.state===`expired`?` · expirat`:``}</span>`,p=e.map(({code:e,name:t,quantity:n,amount:a,unit:o,lots:s=[]})=>i`<li class="quantity-line">
    <div class="quantity-product"><strong>${t}</strong><span class="quantity-meta mono">${e}</span>${s.length?i`<span class="quantity-meta rack-lots">${s.map(f)}</span>`:``}</div>
    <span class="stock-quantity">${n} ${o}</span>
    ${r?i`<button type="button" class="btn btn-sm btn-outline-secondary" data-action="relocate" data-from="${r}"
      data-product="${e}" data-name="${t}" data-amount="${a}" data-unit="${o}" aria-haspopup="dialog" aria-label="Mută ${t} de pe ${r}">Mută</button>`:``}
  </li>`);return i`${d}<ul class="quantity-lines rack-stock-list" role="list" aria-label="Produse în raft">${p}</ul>`}function s(s,c){let l=n(s);if(!l.modal)return;let u=a(l.modal,c,{scrollable:s.matches(`.locations-page`)});function d({code:t,blocked:n,reason:r=``,stock:a=[],fill:s=``,ratio:c=null},l){let d=o(a,n,r,t,s,c),f=n?``:i`<div class="mt-3">
      <label class="form-label" for="rack-reason">Motivul blocării</label>
      <input type="text" class="form-control" id="rack-reason" name="reason" minlength="3" maxlength="120"
             aria-describedby="rack-reason-help" required>
      <p class="form-text mb-0" id="rack-reason-help">Blocarea împiedică depozitarea și culegerea de pe acest raft.</p>
    </div>`,p=n?`unblock`:`block`;u.open({title:`Raftul ${t}`,body:i`${d}${f}`,submit:n?`Deblochează raftul`:`Blochează raftul`,focus:`.btn-close`,from:l,onSubmit:r=>u.send(e(`POST`,`api/locations/${encodeURIComponent(t)}/${p}`,n?void 0:{reason:r.get(`reason`)}),`${t} ${n?`deblocată`:`blocată`}.`)})}function f({from:t,product:n,name:r,amount:a,unit:o},s){let c=Number(a).toLocaleString(`ro-RO`,{maximumFractionDigits:3});u.open({title:`Muți ${r}`,body:i`<p class="putaway-available">
          <span class="mono">${n}</span>
          <span>De pe <strong class="mono">${t}</strong>: <strong>${c} ${o}</strong></span>
        </p>
        <div class="putaway-fields">
          <label class="quantity-field">
            <span>Pe raftul</span>
            <input type="text" class="form-control mono" name="to" autocomplete="off" autocapitalize="characters" spellcheck="false" required>
          </label>
          <label class="quantity-field">
            <span>Cantitatea (${o})</span>
            <input type="number" inputmode="decimal" class="form-control" name="quantity" value="${a}" min="0" max="${a}" step="any" required>
          </label>
        </div>
        <p class="form-text mb-0" data-ref="relocate-hint">Se caută raftul potrivit…</p>`,submit:`Mută`,from:()=>s.isConnected?s:null,onSubmit:i=>{let a=String(i.get(`to`)).trim().toUpperCase(),s=Number(i.get(`quantity`));u.send(e(`POST`,`api/stock/relocate`,{product:n,quantity:s,from:t,to:a}),`${r}: ${s.toLocaleString(`ro-RO`,{maximumFractionDigits:3})} ${o} de pe ${t} pe ${a}.`)}});let d=l.modal;e(`GET`,`api/stock/suggest?product=${encodeURIComponent(n)}&except=${encodeURIComponent(t)}&quantity=${encodeURIComponent(a)}`).then(({location:e,room:t})=>{let n=d.querySelector(`input[name="to"]`),r=d.querySelector(`[data-ref="relocate-hint"]`);if(!n||!r)return;e&&!n.value&&(n.value=e);let i=t!=null&&t<Number(a)?` Acolo încap ${Number(t).toLocaleString(`ro-RO`,{maximumFractionDigits:3})} ${o}.`:``;r.textContent=e?`Raft sugerat: ${e} (după clasa de marfă, loc și distanța de la recepție).${i} Marfa își păstrează ora recepției.`:`Niciun raft liber potrivit: scrie raftul. Marfa își păstrează ora recepției.`}).catch(()=>{let e=d.querySelector(`[data-ref="relocate-hint"]`);e&&(e.textContent=`Scrie raftul pe care muți. Marfa își păstrează ora recepției.`)})}l.scene&&t(async()=>{let{mountLocations3d:e}=await import(`./locations-3d-B2FPF1Em.js`);return{mountLocations3d:e}},__vite__mapDeps([0,1,2,3,4,5,6,7,8,9,10,11,12])).then(({mountLocations3d:e})=>{c.disposed||e(s,c,{scene:JSON.parse(l.scene.textContent),openLocation:d,details:o})}).catch(e=>{console.error(e),l.sceneMessage&&(l.sceneMessage.textContent=`Vederea 3D nu s-a putut încărca. Încearcă din nou sau folosește harta.`)}),s.addEventListener(`click`,r({'[data-action="relocate"]':e=>f(e.dataset,e),'[data-action="location"]':e=>{let{code:t,reason:n,stock:r,fill:i,ratio:a}=e.dataset;d({code:t,reason:n,fill:i,ratio:a?Number(a):null,blocked:e.dataset.blocked===`true`,stock:JSON.parse(r)},e)}}))}export{s as mount};