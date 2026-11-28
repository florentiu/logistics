import{a as e,c as t,d as n,i as r,l as i,n as a,p as o,r as ee,s,u as c}from"./store-WfY88yeu.js";import{d as l,l as u,s as te,t as d,u as f}from"./main-sBGLa-Az.js";import{t as p}from"./action-modal-DRvZOqmk.js";import{i as m,n as h}from"./html-Bb3M8mZK.js";import{n as g,t as ne}from"./routes-map-BQbrkpHw.js";import{a as re,c as _,f as v,h as ie,l as ae,m as y,n as b,p as x,r as S,s as C,t as w,u as T,y as oe}from"./format-CpI2snC7.js";async function E(E,D){let O=l(E),k=document.getElementById(`planning-actions`),A=l(k),j=window.matchMedia(`(max-width: 991.98px)`),M=new Map,N=p(O.modal,D,{scrollable:!0,reload:c}),P=E.dataset.live!==`false`,F=E.dataset.day,I=null,L=!1,R=()=>P?e():I,z=`board`,B=null,V=null,H=!1;function U(){let e=R();if(e)V!==e&&(O.confirmError.textContent=``,O.confirmError.hidden=!0),V=e,B!==null&&Object.hasOwn(w,B)||(B=e.totals.neplanificat.count?`neplanificat`:e.vehicles.some(e=>e.overM3)?`flota`:Object.keys(w).find(t=>e.totals[t]?.count)??`neplanificat`),W(e),se(e),z===`board`?K(e):pe();else{if(!P&&!L){m(O.board,h`<p class="board-empty board-no-plan" role="status">Planul din ${re(F)} nu e confirmat. Alege altă zi.</p>`);return}O.confirmError.textContent=`Planul nu s-a putut încărca.`,O.confirmError.hidden=!1}}function W(e){if(!P){let t=new Date(e.confirmedAt);A.readonly.textContent=`Confirmat pe ${t.toLocaleDateString(`ro-RO`,{day:`2-digit`,month:`2-digit`})} la ${t.toLocaleTimeString(`ro-RO`,{hour:`2-digit`,minute:`2-digit`})} · doar de citit`;return}let t=!e.confirmedAt&&(e.totals.neplanificat.count>0||e.vehicles.some(e=>e.overM3)),n=e.confirmedAt?`Plan confirmat la ${new Date(e.confirmedAt).toLocaleTimeString(`ro-RO`,{hour:`2-digit`,minute:`2-digit`})}`:H?`Se confirmă…`:`Confirmă planul`;A.confirm.disabled=H||!!e.confirmedAt||t,A.confirm.classList.toggle(`btn-success`,!!e.confirmedAt),A.confirm.classList.toggle(`btn-primary`,!e.confirmedAt),A.confirm.setAttribute(`aria-label`,n),A.confirmLabel.textContent=n,A.clear.disabled=e.movesCount===0}function se(e){O.groupPicker.hidden=z!==`board`,m(O.group,h`${Object.keys(w).map(t=>h`<option value="${t}">${x(t).label} · ${y(e.totals[t]?.count??0)}</option>`)}`),O.group.value=B}function G(e){return O.board.querySelector(`[data-order="${CSS.escape(e)}"] [data-open-move]`)}function K(e){let t=O.board.contains(document.activeElement)?document.activeElement.closest(`[data-order]`)?.dataset.order:null;for(let e of O.board.querySelectorAll(`.board-col`))M.set(e.dataset.drop,e.querySelector(`.board-col-body`).scrollTop);let n=j.matches?[B]:Object.keys(w);m(O.board,h`${n.map(t=>ce(t,e))}`);for(let e of O.board.querySelectorAll(`.board-col`))e.querySelector(`.board-col-body`).scrollTop=M.get(e.dataset.drop)??0;t&&(G(t)??O.group).focus({preventScroll:!0})}function ce(e,t){let n=t.orders.filter(t=>t.method===e),r=t.totals[e],i=``;e===`neplanificat`?i=n.length?`Au nevoie de decizia ta`:``:n.length&&(i=`${S(r.parcels,`colet`,`colete`)} · ${T(r.m3)} · ~${_(r.cost)}`);let a;a=e===`flota`?t.vehicles.length?h`${t.vehicles.map(e=>de(e,t))}`:h`<p class="board-empty">Flota nu are vehicule disponibile.</p>`:n.length?e===`neplanificat`?h`${n.map(e=>J(e,!0))}`:h`${le(n).map(([e,n])=>h`
            <div class="board-group-head"><span>${t.zones[e]??e}</span><span>${n.length} · ${T(n.reduce((e,t)=>e+t.m3,0))}</span></div>
            ${n.map(e=>J(e))}`)}`:h`<div class="board-empty">${e===`neplanificat`?`Nicio excepție. Toate comenzile au transport.`:`Nicio comandă.`}</div>`;let o=``;return P&&(e===`neplanificat`&&n.length&&b().length?o=h`<div class="board-col-actions">
             <div class="dropdown">
               <button type="button" class="btn btn-outline-secondary dropdown-toggle" data-bs-toggle="dropdown" aria-expanded="false">Toate la …</button>
               <ul class="dropdown-menu">
                 ${b().map(e=>h`<li><button type="button" class="dropdown-item d-flex align-items-center gap-2" data-move-all="${e}">${v(e)} ${w[e].one}</button></li>`)}
               </ul>
             </div>
           </div>`:e!==`neplanificat`&&n.length&&(o=h`<div class="board-col-actions">
             <button type="button" class="btn btn-outline-secondary" data-move-back="${e}">${d(`arrow-back-up`)} Toate → Neplanificate</button>
           </div>`)),h`
      <section class="board-col ${x(e).cls}" data-drop="${e}">
        <header class="board-col-head">
          <div class="board-col-title">${v(e)}<h2 tabindex="-1">${x(e).label}</h2><span class="board-col-count">${n.length}</span></div>
          ${i?h`<div class="board-col-meta">${i}</div>`:``}
          ${o}
        </header>
        <div class="board-col-body">${a}</div>
      </section>`}function le(e){let t=new Map;for(let n of e)t.has(n.zone)||t.set(n.zone,[]),t.get(n.zone).push(n);return[...t]}let ue=(e,t)=>h`
    <div class="bar">
      <div class="bar-label"><span>${e}</span><span>${y(t*100)}%</span></div>
      ${ie(t,e)}
    </div>`;function de(e,t){let n=e.orders.length?`${S(e.orders.length,`oprire`,`opriri`)} · ${C(e.km)} dus-întors${e.overKm?` (peste ${C(t.settings.maxRouteKm)})`:``} · ~${_(e.cost)}`:`Fără comenzi`;return h`
      <div class="board-vehicle${e.overM3?` is-overloaded`:``}" data-drop="vehicle:${e.id}">
        <div class="board-vehicle-head">
          <strong>${e.plate}</strong>
          <span class="board-vehicle-type">${e.destination?`→ ${e.destination}`:e.type}</span>
          ${t.confirmedAt?h`<a href="${ae(e,t)}">Încărcare 3D</a>`:``}
        </div>
        <div class="board-vehicle-meters">
          ${ue(`Volum`,e.m3/e.capacityM3)}
        </div>
        ${e.overM3?h`<div class="board-vehicle-overload">${d(`alert-triangle`)} Supraîncărcat · ${T(e.m3)} / ${T(e.capacityM3)}</div>`:``}
        <div class="board-vehicle-route${e.overKm?` is-warning`:``}">${n}</div>
        ${e.orders.length?e.orders.map(e=>J(e)):h`<div class="board-empty">Nicio comandă alocată.</div>`}
      </div>`}let q=e=>e.method===`flota`?`vehicle:${e.vehicleId}`:e.method;function J(e,t=!1){let n=e.manual?h`<div class="order-reason is-manual">Mutată manual</div>`:t&&e.reason?h`<div class="order-reason">${e.reason}</div>`:``;return h`
      <article class="order-card" draggable="${P&&!j.matches}" data-order="${e.id}">
        <div class="order-card-top">
          <div class="order-identity">
            ${e.stop?h`<span class="order-stop" title="Oprirea ${e.stop}">${e.stop}</span>`:``}
            <span class="order-id">${e.id}</span>
            <span class="order-time">${e.time}</span>
            ${e.big?h`<span class="order-tag is-big">mare</span>`:``}
            ${e.onTheWay?h`<span class="order-tag is-way" title="${e.reason}">pe drum</span>`:``}
          </div>
          ${P?h`<div class="order-actions">
            ${e.method===`neplanificat`?``:h`<button type="button" class="btn btn-sm order-back d-none d-lg-inline-flex" data-move="neplanificat" title="Trimite înapoi în Neplanificate" aria-label="Trimite ${e.id} înapoi în Neplanificate">${d(`arrow-back-up`)}</button>`}
            <button type="button" class="btn btn-sm btn-outline-secondary order-move" data-open-move aria-haspopup="dialog" aria-label="Mută comanda ${e.id}">Mută</button>
          </div>`:``}
        </div>
        <div class="order-client"><span>${e.client}</span><span class="order-qty">${S(e.parcels,`colet`,`colete`)} · ${T(e.m3)}</span></div>
        <div class="order-meta">${e.city}, ${e.county} · ${C(e.km)}${e.cost?` · ~${_(e.cost)}`:``}</div>
        ${n}
      </article>`}function fe(e){let t=V?.orders.find(t=>t.id===e);if(!t)return;let n=q(t),r=(e,t)=>h`<option value="${e}"${n===e?h` selected`:``}>${t}</option>`,i=b();N.open({title:`Mută comanda ${t.id}`,body:h`
        <p class="small text-body-secondary mb-3">${t.client} · ${t.city}, ${t.county}</p>
        <label class="form-label" for="planning-destination">Destinație</label>
        <select class="form-select" id="planning-destination" data-ref="destination" data-current="${n}">
          ${V.fleet.length?h`<optgroup label="Flotă proprie">${V.fleet.map(e=>r(`vehicle:${e.id}`,e.plate))}</optgroup>`:``}
          ${i.length?h`<optgroup label="Transportatori">${i.map(e=>r(e,x(e).one))}</optgroup>`:``}
          ${r(`neplanificat`,`Neplanificate`)}
          ${t.manual?r(``,`Revino la propunerea automată`):``}
        </select>
        <a class="small d-inline-block mt-3" data-parcel-link href="${oe(`labels?parcel=${encodeURIComponent(t.id)}-01`)}">${d(`tag`)} Foi colete (${y(t.parcels)})</a>`,submit:`Mută comanda`,ready:!1,from:()=>G(e)??(j.matches?O.group:O.board.querySelector(`.board-col h2`)),onSubmit:()=>{let t=O.destination,n=t.selectedOptions[0].textContent,r=t.value;N.send(s(e,r||null),r?`${e} → ${n}`:`${e} revine la propunerea automată.`,{reload:!1})}})}D.on(O.modal,`change`,u({'[data-ref="destination"]':e=>N.ready(e.value!==e.dataset.current)})),D.on(O.modal,`click`,u({"[data-parcel-link]":(e,t)=>{f(t)&&(t.preventDefault(),N.close(()=>te(e.href)))}}));let Y=null;function pe(){Y??=g(O.map,{popup:me,keepPopupInView:!0,onPopupClick:u({"[data-move]":e=>{Y.map.closePopup(),X(e.dataset.order,e.dataset.move)}})}),Y.update(V)}let me=e=>ne(e,V,Y.colorOf,P);function he(e){z=e;for(let e of k.querySelectorAll(`[data-view]`)){let t=e.dataset.view===z;e.classList.toggle(`active`,t),e.setAttribute(`aria-pressed`,t)}O.board.hidden=z!==`board`,O.map.hidden=z!==`map`,V&&U()}D.on(O.group,`change`,()=>{B=O.group.value,V&&K(V)}),D.on(j,`change`,()=>{z===`board`&&V&&K(V)});function X(e,t){let n=V.orders.find(t=>t.id===e);n&&t!==q(n)&&s(e,t||null).catch(e=>o(e.message,`danger`))}async function ge(){if(V&&!A.confirm.disabled){H=!0,O.confirmError.textContent=``,O.confirmError.hidden=!0,W(V);try{await ee(),o(`Planul e confirmat.`,`success`)}catch(e){O.confirmError.textContent=e.message,O.confirmError.hidden=!1}finally{H=!1,D.disposed||W(V)}}}E.addEventListener(`click`,u({"[data-open-move]":e=>fe(e.closest(`[data-order]`).dataset.order),"[data-move]":e=>X(e.closest(`[data-order]`)?.dataset.order??e.dataset.order,e.dataset.move),"[data-move-all]":e=>{let n=V.orders.filter(e=>e.method===`neplanificat`).map(e=>e.id),r=e.dataset.moveAll;t(n,r).then(()=>o(`Am mutat ${S(n.length,`comandă`,`comenzi`)} la ${x(r).one}.`)).catch(e=>o(e.message,`danger`))},"[data-move-back]":e=>{let n=e.dataset.moveBack,r=V.orders.filter(e=>e.method===n).map(e=>e.id);window.confirm(`Trimiți înapoi în Neplanificate ${S(r.length,`comanda`,`comenzile`)} de la ${x(n).label}?`)&&t(r,`neplanificat`).then(()=>o(`Am trimis înapoi în Neplanificate ${S(r.length,`comandă`,`comenzi`)}.`)).catch(e=>o(e.message,`danger`))}})),D.on(k,`change`,e=>{e.target.matches(`input[type="date"]`)&&A.day.requestSubmit()}),D.on(k,`click`,u({"[data-view]":e=>he(e.dataset.view),'[data-action="clear-moves"]':()=>{V?.movesCount?a().then(()=>o(`Am anulat mutările. Totul e din nou după propunerea automată.`)).catch(e=>o(e.message,`danger`)):o(`Nu ai nicio mutare manuală.`,`primary`)},'[data-action="confirm"]':()=>ge()}));let Z=null,Q=null,$=e=>{Q!==e&&(Q?.classList.remove(`is-drop-target`),Q=e,Q?.classList.add(`is-drop-target`))};if(O.board.addEventListener(`dragstart`,e=>{let t=e.target.closest?.(`[data-order]`);t&&P&&!j.matches&&(Z=t.dataset.order,e.dataTransfer.effectAllowed=`move`,e.dataTransfer.setData(`text/plain`,Z),requestAnimationFrame(()=>t.classList.add(`is-dragging`)))}),O.board.addEventListener(`dragend`,e=>{e.target.closest?.(`[data-order]`)?.classList.remove(`is-dragging`),$(null),Z=null}),O.board.addEventListener(`dragover`,e=>{if(!Z)return;let t=e.target.closest?.(`[data-drop]`);t?(e.preventDefault(),e.dataTransfer.dropEffect=`move`,$(t)):$(null)}),O.board.addEventListener(`dragleave`,e=>{O.board.contains(e.relatedTarget)||$(null)}),O.board.addEventListener(`drop`,e=>{let t=e.target.closest?.(`[data-drop]`);if(!t||!Z)return;e.preventDefault();let n=Z;$(null),Z=null,X(n,t.dataset.drop)}),await i,!D.disposed){if(D.cleanup(()=>Y?.destroy()),P)D.cleanup(n(U));else{try{I=await r(F)}catch(e){L=!0,o(e.message,`danger`)}if(D.disposed)return}U()}}export{E as mount};