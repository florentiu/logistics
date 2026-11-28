import{a as e,d as t,i as n,l as r,p as i,s as a}from"./store-WfY88yeu.js";import{n as o,r as s,t as c}from"./routes-map-BQbrkpHw.js";import{d as l,l as u,t as d}from"./main-sBGLa-Az.js";import{a as f,h as p,l as m,m as h,r as g,s as _,t as v,u as y,y as b}from"./format-CpI2snC7.js";import{i as x,n as S}from"./html-Bb3M8mZK.js";var C=e=>{let t=Math.round(e),n=Math.floor(t/60),r=t%60;return n?`${n} h ${String(r).padStart(2,`0`)} min`:`${r} min`};function w(e,t,n){return S`
    <li>
      <button type="button" class="trip-row" data-vehicle="${e.id}" aria-controls="trips-details"
          aria-pressed="${n===e.id}" style="--trip-color:${t}">
        <span class="trip-swatch" aria-hidden="true"></span>
        <span class="trip-row-main">
          <strong class="mono">${e.plate}</strong>
          <span>${e.destination} · ${g(e.orders.length,`oprire`,`opriri`)}</span>
        </span>
        <span class="trip-row-km num${e.overKm?` text-danger`:``}">${_(e.km)}</span>
        ${d(`chevron-right`)}
      </button>
    </li>`}function T(e,t,n,r){let i=e.orders.filter(e=>e.onTheWay).length,a=e.orders.map(e=>S`
    <li>
      <span class="trip-stop-num">${e.stop}</span>
      <div class="trip-stop-info">
        <div><strong>${e.city}</strong> <span class="trip-stop-code mono">${e.id}</span></div>
        <div class="trip-stop-meta">${e.client} · ${g(e.parcels,`colet`,`colete`)} · ${y(e.m3)}</div>
        ${e.onTheWay?S`<span class="order-tag is-way">pe drum${e.detour>0?` +${_(e.detour)}`:``}</span>`:``}
        ${e.big?S`<span class="order-tag is-big">mare</span>`:``}
      </div>
    </li>`),o=encodeURIComponent(e.id),s=[...r?[S`<a class="btn btn-sm btn-outline-secondary" href="${b(`labels?trip=${o}`)}">${d(`tag`)} Foi colete</a>`]:[],...n.confirmedAt?[S`<a class="btn btn-sm btn-outline-secondary" href="${m(e,n)}">${d(`truck-loading`)} Încărcare 3D</a>`]:[]];return S`
    <header class="app-card-head">
      <h2 id="trips-detail-title">Opriri · <span class="mono">${e.plate}</span></h2>
      <span class="ms-auto small text-body-secondary">${g(e.orders.length,`oprire`,`opriri`)}</span>
    </header>
    <div class="trip-details-meta">
      <div>${e.type} · ~${C(e.minutes)} la volan${i?` · ${g(i,`colet mic luat`,`colete mici luate`)} pe drum`:``}
        ${e.overKm?S` · <span class="text-danger fw-semibold">peste ${_(n.settings.maxRouteKm)}</span>`:``}
      </div>
      <div class="trip-load">
        <span>${y(e.m3)} / ${y(e.capacityM3)}</span>
        ${p(e.m3/e.capacityM3,`Volum ${e.plate}`)}
      </div>
      ${s.length?S`<div class="trip-actions">${s}</div>`:``}
    </div>
    <ol class="trip-stops" role="list" aria-label="Opriri în ordinea traseului" tabindex="0" style="--trip-color:${t}">${a}</ol>`}async function E(d,p){let m=l(d),g=window.matchMedia(`(min-width: 992px)`),_=new URLSearchParams(location.search).get(`v`),y=d.dataset.live!==`false`,b=d.dataset.day,C=document.getElementById(`trips-actions`),E=null,D=!1,O=()=>y?e():E,k=_,A=!1,j=null;function M(e=!1){let t=O();!m.mapPanel.hidden&&t&&(j||(j=o(m.map,{popup:e=>c(e,O(),j.colorOf,y),keepPopupInView:!0,onPopupClick:u({"[data-move]":e=>{let{order:t,move:n}=e.dataset;j.map.closePopup(),a(t,n||null).then(e=>{let n=e.orders.find(e=>e.id===t),r=e.vehicles.find(e=>e.id===n?.vehicleId);i(r?`${t} → ${r.plate}, oprirea ${n.stop}`:`${t} → ${v[n?.method]?.one??`propunerea automată`}`)}).catch(e=>i(e.message,`danger`))}})}),p.cleanup(()=>j.destroy())),j.update(t,k),e&&j.focus(k))}function N(){m.panel.hidden=!g.matches&&A,m.mapPanel.hidden=!g.matches&&!A;for(let e of d.querySelectorAll(`[data-view]`)){let t=e.dataset.view===`map`===A;e.classList.toggle(`active`,t),e.setAttribute(`aria-pressed`,t)}}function P(e){let t=e.vehicles.findIndex(e=>e.id===k),n=e.vehicles[t];m.detail.hidden=!n,n?x(m.detail,T(n,s(t),e,y)):m.detail.replaceChildren()}function F(){let e=O();if(!e){x(m.trips,!y&&!D?S`<p class="trips-empty" role="status">Planul din ${f(b)} nu e confirmat. Alege altă zi.</p>`:S`<p class="trips-empty" role="alert">Planul nu s-a putut încărca.</p>`);return}e.vehicles.filter(e=>e.orders.length).some(e=>e.id===k)||(k=null);let t=m.trips.contains(document.activeElement)?document.activeElement.dataset.vehicle:null,n=e.vehicles.filter(e=>!e.orders.length),r=m.trips.querySelector(`.trips-idle-group`)?.open??n.some(e=>e.id===_),i=e.vehicles.flatMap((e,t)=>e.orders.length?[w(e,s(t),k)]:[]);x(m.trips,S`
      ${i.length?S`<ul class="trips-routes" aria-label="Vehicule cu cursă">${i}</ul>`:S`<p class="trips-empty">${y?`Nu sunt curse planificate pentru azi.`:`Planul din ${f(b)} nu are curse ale flotei.`}</p>`}
      ${n.length?S`<details class="trips-idle-group"${r?S` open`:``}>
        <summary>Fără cursă <span class="num">${h(n.length)}</span></summary>
        <ul class="trips-idle">
          ${n.map(e=>S`<li${e.id===_?S` aria-current="true"`:``}><strong class="mono">${e.plate}</strong><span>${e.type}</span></li>`)}
        </ul>
      </details>`:``}`),t&&m.trips.querySelector(`[data-vehicle="${CSS.escape(t)}"]`)?.focus({preventScroll:!0}),P(e),M()}function I(e){let t=O();if(!t)return;k=k===e?null:e,_=null,m.trips.querySelector(`.trips-idle [aria-current]`)?.removeAttribute(`aria-current`);for(let e of m.trips.querySelectorAll(`[data-vehicle]`))e.setAttribute(`aria-pressed`,e.dataset.vehicle===k);let n=new URL(window.location.href);k?n.searchParams.set(`v`,k):n.searchParams.delete(`v`),history.replaceState(history.state,``,n),P(t),M(!0)}if(m.trips.addEventListener(`click`,u({"[data-vehicle]":e=>I(e.dataset.vehicle)})),d.querySelector(`.trips-views`).addEventListener(`click`,u({"[data-view]":e=>{A=e.dataset.view===`map`,N(),M(!0)}})),p.on(g,`change`,()=>{N(),M(!0)}),p.on(C,`change`,e=>{e.target.matches(`input[type="date"]`)&&e.target.form?.requestSubmit()}),await r,!p.disposed){if(y)p.cleanup(t(F));else{try{E=await n(b)}catch(e){D=!0,i(e.message,`danger`)}if(p.disposed)return;if(E){let e=new Date(E.confirmedAt);l(C).readonly.textContent=`Confirmat pe ${e.toLocaleDateString(`ro-RO`,{day:`2-digit`,month:`2-digit`})} la ${e.toLocaleTimeString(`ro-RO`,{hour:`2-digit`,minute:`2-digit`})} · doar de citit`}}N(),F(),k&&M(!0)}}export{E as mount};