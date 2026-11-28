import{t as e,u as t}from"./store-WfY88yeu.js";import{t as n}from"./editor-viewport-g3mE3UJG.js";import{g as r,m as i,r as a,u as o}from"./format-CpI2snC7.js";import{d as s,l as c}from"./main-sBGLa-Az.js";import{i as l,n as u}from"./html-Bb3M8mZK.js";var d=(e,t,n,r=``)=>u`
  <div>
    <label class="form-label" for="f-${e}">${t}</label>
    ${n}
    <div class="invalid-feedback" id="err-${e}" data-error="${e}"></div>
    ${r?u`<div class="form-text">${r}</div>`:``}
  </div>`,f=(e,t,n=`1`)=>u`<input type="number" class="form-control" id="f-${e}" name="${e}" value="${t}" min="0" step="${n}" required>`,p=(e,t)=>u`<time-field><input type="time" class="form-control" id="f-${e}" name="${e}" value="${t}" required></time-field>`,m=(e,t,n=``)=>u`<input type="text" class="form-control" id="f-${e}" name="${e}" value="${t}" ${n}>`,h=(e,t,n,r=``)=>u`
  <section class="app-card" id="settings-${e}" data-settings-section="${e}" aria-labelledby="heading-${e}" hidden>
    <header class="app-card-head">
      <h2 id="heading-${e}" tabindex="-1">${t}</h2>
      ${r}
    </header>
    ${n}
  </section>`;function g(e,t,n,r){let i=`carriers[${t}]`,a=Object.entries(n.integrations).map(([t,n])=>u`<option value="${t}"${e.integration===t?u` selected`:``}>${n}</option>`),o=Array.from({length:n.colors},(e,t)=>t+1).map(t=>u`<option value="${t}"${e.color===t?u` selected`:``}>Culoarea ${t}</option>`);return u`
    <div class="settings-carrier" data-carrier="${e.id}">
      <div class="settings-carrier-fields settings-fields">
        ${d(`${i}.name`,`Transportator`,m(`${i}.name`,e.name,u`maxlength="60" required`))}
        ${d(`${i}.perParcel`,`Lei / colet`,f(`${i}.perParcel`,e.perParcel??``,`0.1`))}
        <div class="settings-carrier-integration">${d(`${i}.integration`,`Integrare`,u`<select class="form-select" id="f-${i}.integration" name="${i}.integration">${a}</select>`)}</div>
        ${d(`${i}.color`,`Culoare`,u`<div class="settings-color">
          <span class="method-dot lane-carrier-${e.color}" data-ref="dot"></span>
          <select class="form-select" id="f-${i}.color" name="${i}.color" data-action="carrier-color">${o}</select>
        </div>`)}
      </div>
      ${_(e,t,n,r)}
      ${r?u`<div class="settings-carrier-actions"><button type="button" class="btn btn-sm btn-outline-danger" data-action="carrier-remove" aria-label="Șterge transportatorul ${e.name||String(t+1)}"${n.only?u` disabled`:``}>Șterge</button></div>`:``}
    </div>`}function _(e,t,n,r){let i=e.options??{},a=`carriers[${t}]`,o=!!n.apiKeys?.[e.id],s=(e,t,n,r=``)=>d(`${a}.${e}`,t,u`<input class="form-control" id="f-${a}.${e}" name="${a}.${e}" value="${n??``}" ${r}>`);return u`
    <div class="settings-integration" data-integration-for="${t}"${e.integration===`innoship`?``:u` hidden`}>
      <h3>Conectare Innoship</h3>
      <div class="settings-fields">
        ${r?s(`apiKey`,`Cheia API Innoship`,``,u`type="password" autocomplete="new-password" placeholder="${o?`Salvată`:`Din contul Innoship`}"`):``}
        ${s(`options.location`,`Locația (depozitul din Innoship)`,i.location)}
        ${s(`options.courierId`,`Curier (opțional, id Innoship)`,i.courierId,u`type="number" min="1" step="1" placeholder="Innoship alege"`)}
        ${s(`options.serviceId`,`Serviciu`,i.serviceId??1,u`type="number" min="1" step="1"`)}
      </div>
    </div>`}var v=e=>e==null||String(e).trim()===``?null:Number(e);async function y(_,y){let b=s(_),x=s(_,`data-action`),S=e=>_.elements.namedItem(e),C=e=>_.querySelector(`[data-error="${CSS.escape(e)}"]`),w=b.editor,T=w.querySelector(`fieldset`),E=b.section,D=[..._.querySelectorAll(`[data-section]`)],O=_.querySelector(`[type="submit"]`),k=_.dataset.canEdit===`true`,A=`program`,j,M,N=!1,P=!1,F=0,I=0,L=null;n(_,y);function R(e){A=e,E.value=e;for(let t of D)t.dataset.section===e?t.setAttribute(`aria-current`,`true`):t.removeAttribute(`aria-current`);for(let t of b.cards.children)t.hidden=t.dataset.settingsSection!==e;w.scrollTop=0}function z(){return[..._.querySelectorAll(`[data-carrier]`)].map((e,t)=>{let n=e=>S(`carriers[${t}].${e}`)?.value;return{id:e.dataset.carrier,name:n(`name`),perParcel:v(n(`perParcel`)),integration:n(`integration`),color:Number(n(`color`)),apiKey:n(`apiKey`)??``,options:{location:n(`options.location`)??``,courierId:v(n(`options.courierId`)),serviceId:v(n(`options.serviceId`))}}})}function B(){let e=e=>S(e).value,t=[`bigParcels`,`bigM3`,`maxRouteKm`,`maxDetourKm`,`maxDetourBigKm`,`costPerKm`],n=[`name`,`cui`,`street`,`number`,`postalCode`];return{cutoff:e(`cutoff`),planningEnd:e(`planningEnd`),depot:e(`depot`),rotation:e(`rotation`),...Object.fromEntries(t.map(t=>[t,v(e(t))])),carriers:z(),company:Object.fromEntries(n.map(t=>[t,e(`company.${t}`)])),smallByZone:Object.fromEntries(Object.keys(j.zones).map(t=>[t,e(`smallByZone[${t}]`)]))}}function V(){T.disabled=!k||P,k&&(O.disabled=!j||P||!N,x.defaults.disabled=!j||P)}function H(){let e=JSON.stringify(B())!==M;e!==N&&(b.status.textContent=e?`Modificări nesalvate`:``),N=e,V()}async function U(t){let n=b.webhook,r=++I;if(n.hidden=!0,k&&t.some(e=>e.integration===`innoship`))try{let{innoship:t}=await e(`GET`,`api/shipments/webhooks`);if(r!==I||y.disposed)return;l(n,u`Adresă webhook pentru actualizarea stărilor în Innoship <code class="user-select-all">${t}</code>`),n.hidden=!1}catch{}}function W(e,t={}){let n={...j.carrier,only:e.length===1};l(b.carriers,u`${e.map((e,t)=>g(e,t,n,k))}`);for(let n of Object.keys(j.zones)){let r=S(`smallByZone[${n}]`),i=t[n]??r.value;l(r,u`${e.map(e=>u`<option value="${e.id}"${e.id===i?u` selected`:``}>${e.name||`Transportator fără nume`}</option>`)}`)}U(e)}function G(){let{settings:e,cities:t,zones:n,fleet:a,rotations:s=[]}=j,c=e=>u`<div class="app-card-body settings-fields">${e}</div>`;l(b.cards,u`
      ${h(`program`,`Program și depozit`,c(u`
        ${d(`cutoff`,`Ora limită pentru comenzi`,p(`cutoff`,e.cutoff),`Comenzile primite după această oră intră în planul de mâine.`)}
        ${d(`planningEnd`,`Planul se confirmă până la`,p(`planningEnd`,e.planningEnd))}
        ${d(`depot`,`Depozit (de unde pleacă mașinile)`,u`<select class="form-select" id="f-depot" name="depot">${t.map(t=>u`<option${t===e.depot?u` selected`:``}>${t}</option>`)}</select>`)}
        ${d(`rotation`,`Rotația stocului`,u`<select class="form-select" id="f-rotation" name="rotation">${s.map(t=>u`<option value="${t.key}"${t.key===e.rotation?u` selected`:``}>${t.title}</option>`)}</select>`,u`Din ce lot și de pe ce raft se culege întâi, pentru produsele fără o regulă pe fișă (Depozit → Produse). <span data-ref="rotation-help">${s.find(t=>t.key===e.rotation)?.description??``}</span>`)}
      `))}
      ${h(`firma`,`Firmă`,c(u`
        ${d(`company.name`,`Denumirea firmei`,m(`company.name`,e.company.name,u`required`))}
        ${d(`company.cui`,`CUI (fără RO)`,m(`company.cui`,e.company.cui,u`inputmode="numeric"`),`Apare la expeditor, pe foile coletelor.`)}
        ${d(`company.street`,`Strada depozitului`,m(`company.street`,e.company.street),`Locul de plecare este ${e.depot}.`)}
        ${d(`company.number`,`Număr`,m(`company.number`,e.company.number))}
        ${d(`company.postalCode`,`Cod poștal`,m(`company.postalCode`,e.company.postalCode,u`inputmode="numeric"`))}
      `))}
      ${h(`reguli`,`Reguli de planificare`,c(u`
        ${d(`bigParcels`,`Comandă mare de la (cutii)`,f(`bigParcels`,e.bigParcels),`Comenzile cu palet sunt mereu mari.`)}
        ${d(`bigM3`,`Comandă mare de la (m³)`,f(`bigM3`,e.bigM3,`0.1`))}
        ${d(`maxRouteKm`,`Cursă maximă pe zi, dus-întors (km)`,f(`maxRouteKm`,e.maxRouteKm),`Mutările manuale pot depăși limita, cu avertisment.`)}
        ${d(`maxDetourBigKm`,`Ocol maxim pentru o comandă mare (km)`,f(`maxDetourBigKm`,e.maxDetourBigKm))}
        ${d(`maxDetourKm`,`Ocol maxim pentru colete mici (km)`,f(`maxDetourKm`,e.maxDetourKm),`Coletele mici aflate pe traseu pot pleca cu flota proprie.`)}
        ${d(`costPerKm`,`Cost pe km (lei)`,f(`costPerKm`,e.costPerKm,`0.1`))}
      `))}
      ${h(`transportatori`,`Transportatori`,u`
        <div class="app-card-body settings-carriers">
          <div class="invalid-feedback" id="err-carriers" data-error="carriers"></div>
          <div data-ref="carriers"></div>
          <div class="form-text" data-ref="webhook" hidden></div>
        </div>`,k?u`<button type="button" class="btn btn-sm btn-outline-secondary ms-auto" data-action="carrier-add">Adaugă transportator</button>`:``)}
      ${h(`zone`,`Transport pe zone`,c(Object.entries(n).map(([e,t])=>d(`smallByZone[${e}]`,t,u`<select class="form-select" id="f-smallByZone[${e}]" name="smallByZone[${e}]"></select>`))))}
      ${h(`flota`,`Vehiculele flotei`,a.length?u`
        <table class="table app-table settings-fleet align-middle">
          <thead><tr><th scope="col">Mașină</th><th scope="col" class="num">Volum</th><th scope="col" class="num">Spațiu (L × l × h)</th></tr></thead>
          <tbody>${a.map(e=>u`
            <tr>
              <td><strong class="mono">${e.plate}</strong><span class="d-block small text-body-secondary">${e.type}</span></td>
              <td class="num">${o(e.cargo.l*e.cargo.w*e.cargo.h/1e6)}</td>
              <td class="num">${i(e.cargo.l/100,2)} × ${i(e.cargo.w/100,2)} × ${i(e.cargo.h/100,2)} m</td>
            </tr>`)}</tbody>
        </table>`:u`<p class="app-card-body mb-0">Nu sunt vehicule în flotă.</p>`)}`),W(e.carriers,e.smallByZone),r(e.carriers),M=JSON.stringify(B()),N=!1,b.loading.hidden=!0,E.disabled=!1;for(let e of D)e.disabled=!1;R(A),V()}function K(e){return(S(e)??C(e))?.closest(`[data-settings-section]`)?.dataset.settingsSection}function q(){let e=Object.keys(L?.fields??{}),t=new Map;for(let n of e){let e=K(n);e&&t.set(e,(t.get(e)??0)+1)}b.errors.hidden=!L,b.errorText.textContent=L?`${L.message}${e.length>1?` ${a(e.length,`eroare`,`erori`)}.`:``}`:``,x.firstError.hidden=t.size===0;for(let e of D){let n=e.querySelector(`[data-section-errors]`),r=t.get(e.dataset.section)??0;n.textContent=r?a(r,`eroare`,`erori`):``,n.hidden=!r}for(let e of E.options){e.dataset.title??=e.textContent;let n=t.get(e.value);e.textContent=n?`${e.dataset.title} · ${a(n,`eroare`,`erori`)}`:e.dataset.title}}function J(e){let t=S(e);t?.classList.remove(`is-invalid`),t?.removeAttribute(`aria-invalid`),t?.removeAttribute(`aria-describedby`);let n=C(e);n&&(n.textContent=``),L?.fields&&Object.hasOwn(L.fields,e)&&(delete L.fields[e],Object.keys(L.fields).length===0&&(L=null))}function Y(){let e=Object.keys(L?.fields??{}).find(e=>K(e));if(!e)return;let t=K(e);R(t),(S(e)??document.getElementById(`heading-${t}`))?.focus()}function X(e){for(let e of Object.keys(L?.fields??{}))J(e);L={message:e.message,fields:{...e.fields}};for(let[e,t]of Object.entries(L.fields)){let n=C(e),r=S(e);n&&(n.textContent=t),r&&(r.classList.add(`is-invalid`),r.setAttribute(`aria-invalid`,`true`),n&&r.setAttribute(`aria-describedby`,n.id))}q()}async function Z(n){if(!k||P||!j||n===`PUT`&&!N)return;let r=n===`PUT`?B():void 0;P=!0,V(),b.status.textContent=`Se salvează…`;let i=!1;try{let i=await e(n,`api/settings`,r);if(y.disposed)return;j=i,L=null,G(),q(),b.status.textContent=n===`PUT`?`Setările au fost salvate.`:`Valorile implicite au fost restaurate.`,t()}catch(e){if(y.disposed)return;i=!0,X(e),b.status.textContent=N?`Modificări nesalvate`:``}finally{P=!1,y.disposed||(V(),i&&Y())}}function Q(e,t){let n=z();if(e){let e=new Set(n.map(e=>e.color)),t=Array.from({length:j.carrier.colors},(e,t)=>t+1).find(t=>!e.has(t))??1;n.push({id:`nou:${++F}`,name:``,perParcel:0,integration:`manual`,color:t})}else{if(n.length<=1)return;let e=t.closest(`[data-carrier]`).dataset.carrier;n.splice(n.findIndex(t=>t.id===e),1)}for(let e of Object.keys(L?.fields??{}))(e.startsWith(`carriers`)||e.startsWith(`smallByZone[`))&&J(e);W(n),q(),H(),(e?S(`carriers[${n.length-1}].name`):x.carrierAdd)?.focus()}_.addEventListener(`submit`,e=>{e.preventDefault(),Z(`PUT`)}),E.addEventListener(`change`,()=>R(E.value));let $=e=>(...t)=>{k&&j&&!P&&e(...t)};_.addEventListener(`click`,c({"[data-section]":e=>{j&&R(e.dataset.section)},'[data-action="first-error"]':()=>Y(),'[data-action="carrier-add"]':$(()=>Q(!0)),'[data-action="carrier-remove"]':$(e=>Q(!1,e)),'[data-action="defaults"]':$(()=>{window.confirm(`Revii la valorile implicite pentru setările firmei?`)&&Z(`DELETE`)})})),_.addEventListener(`input`,e=>{if(!k||!j||!e.target.name)return;let t=e.target;if(J(t.name),q(),/^carriers\[\d+\]\.name$/.test(t.name)){let e=t.closest(`[data-carrier]`).dataset.carrier;for(let n of _.querySelectorAll(`select[name^="smallByZone["] option[value="${CSS.escape(e)}"]`))n.textContent=t.value||`Transportator fără nume`}H()}),_.addEventListener(`change`,c({'[name^="carriers["][name$="].integration"]':$(e=>{let t=e.name.match(/^carriers\[(\d+)\]/)[1];_.querySelector(`[data-integration-for="${t}"]`).hidden=e.value!==`innoship`,U(z())}),'[data-action="carrier-color"]':$(e=>{s(e.closest(`[data-carrier]`)).dot.className=`method-dot lane-carrier-${e.value}`}),'[name="rotation"]':e=>{let t=_.querySelector(`[data-ref="rotation-help"]`);t&&(t.textContent=j.rotations?.find(t=>t.key===e.value)?.description??``)}})),y.guard(()=>N?`Ai modificări nesalvate la setări. Pleci fără să le salvezi?`:null);try{j=await e(`GET`,`api/settings`),y.disposed||G()}catch(e){y.disposed||(b.loading.textContent=`Setările nu s-au putut încărca.`,X(e))}}export{y as mount};