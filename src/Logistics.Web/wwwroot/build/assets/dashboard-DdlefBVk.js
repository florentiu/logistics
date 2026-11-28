const __vite__mapDeps=(i,m=__vite__mapDeps,d=(m.f||(m.f=["assets/gridstack-G-XCdywQ.css"])))=>i.map(i=>d[i]);
import{a as e,d as t,l as n,p as r,t as i}from"./store-WfY88yeu.js";import{c as a,f as o,h as s,i as c,m as l,n as u,p as d,r as f,s as p,u as m,y as h}from"./format-CpI2snC7.js";import{i as g,n as _,t as v}from"./html-Bb3M8mZK.js";import{c as y,d as b,l as x,t as S}from"./main-sBGLa-Az.js";var C=40,w=6;async function T(r,i){let v=b(r),y=v.kpis,x=v.kpiStatus,C=[v.methods,v.fleet,v.zones];function w(e){let t=c(e),n={comenzi:`până la ${e.cutoff} se primesc comenzile pentru planul de azi`,planificare:`până la ${e.planningEnd} trebuie confirmat planul`};return _`
      <div class="kpi-label">${t.title}</div>
      <div class="kpi-value">${t.left??t.until}</div>
      ${n[t.id]?_`<div class="kpi-note">${n[t.id]}</div>`:``}`}function T(){let t=v.phase,n=e();t&&n&&g(t,w(n.settings))}function D(){let t=e();if(!t){y.replaceChildren(),y.removeAttribute(`aria-busy`),x.classList.remove(`visually-hidden`),x.textContent=`Planul nu s-a putut încărca.`;for(let e of C)g(e,_`<p class="dash-empty">Planul nu s-a putut încărca.</p>`),e.removeAttribute(`aria-busy`);return}let n=[`flota`,...u(),`neplanificat`],r=t.orders.reduce((e,t)=>e+t.m3,0),i=t.orders.reduce((e,t)=>e+t.parcels,0),c=t.totals.neplanificat.count,b=t.confirmedAt?new Date(t.confirmedAt).toLocaleTimeString(`ro-RO`,{hour:`2-digit`,minute:`2-digit`}):null;g(y,_`
      <div class="kpi" data-ref="phase">${w(t.settings)}</div>
      <div class="kpi">
         <div class="kpi-label">Comenzi în planul de azi</div>
         <div class="kpi-value">${l(t.orders.length)}</div>
         <div class="kpi-note">${f(i,`colet`,`colete`)} · ${m(r)}${t.tomorrow.length?` · ${l(t.tomorrow.length)} pentru mâine`:``}</div>
       </div>
      <a class="kpi is-link ${c?`is-danger`:`is-success`}" href="${h(`planning`)}">
         ${S(`chevron-right`)}
         <div class="kpi-label">Comenzi fără transport</div>
         <div class="kpi-value">${l(c)}</div>
         <div class="kpi-note">${c?`Vezi în Planificare`:`Toate comenzile au transport`}</div>
       </a>
      <a class="kpi is-link${b?` is-success`:``}" href="${h(`planning`)}">
         ${S(`chevron-right`)}
         <div class="kpi-label">Planul de azi</div>
         <div class="kpi-value">${b?`Confirmat`:`Neconfirmat`}</div>
         <div class="kpi-note">${b?`la ${b}`:`de confirmat până la ${t.settings.planningEnd}`}</div>
       </a>`),y.removeAttribute(`aria-busy`),x.classList.add(`visually-hidden`),x.textContent=``;function T(e){let n=t.totals[e];return _`
        <tr>
          <td>
            <span class="d-inline-flex align-items-center gap-2">${o(e)} ${d(e).label}</span>
            <span class="dash-table-detail d-sm-none">${f(n.parcels,`colet`,`colete`)} · ${m(n.m3)}</span>
          </td>
          <td class="num">${l(n.count)}</td>
          <td class="num d-none d-sm-table-cell">${l(n.parcels)}</td>
          <td class="num d-none d-sm-table-cell">${m(n.m3)}</td>
          <td class="num dash-cost">${e===`neplanificat`?`—`:`~${a(n.cost)}`}</td>
        </tr>`}g(v.methods,_`
      <table class="table app-table">
        <thead><tr>
          <th scope="col">Metodă</th>
          <th scope="col" class="num">Comenzi</th>
          <th scope="col" class="num d-none d-sm-table-cell">Colete</th>
          <th scope="col" class="num d-none d-sm-table-cell">Volum</th>
          <th scope="col" class="num">Cost estimat</th>
        </tr></thead>
        <tbody>${n.map(T)}</tbody>
      </table>`),g(v.fleet,t.vehicles.length?_`${t.vehicles.map(e=>{let t=e.capacityM3?e.m3/e.capacityM3:0,n=`${h(`trips`)}?v=${encodeURIComponent(e.id)}`;return _`
          <div class="fleet-row">
            <a href="${n}" class="fw-semibold">${e.plate}</a>
            ${s(t,`Volum ${e.plate}`)}
            <span class="fleet-metrics text-body-secondary">${l(t*100)}% volum · ${f(e.orders.length,`oprire`,`opriri`)} · ${p(e.km)}</span>
          </div>`})}`:_`<p class="dash-empty">Flota nu are vehicule.</p>`);let E={flota:`Flotă`,neplanificat:`Nepl.`};g(v.zones,_`
      <table class="table app-table">
        <thead>
          <tr>
            <th scope="col">Zonă</th><th scope="col" class="num">Total</th>
            ${n.map(e=>_`<th scope="col" class="num d-none d-sm-table-cell" title="${d(e).label}"><span class="d-inline-flex align-items-center gap-1">${o(e)} ${E[e]??d(e).label}</span></th>`)}
          </tr>
        </thead>
        <tbody>
          ${t.byZone.map(e=>_`
            <tr>
              <td>
                ${e.name}
                ${e.total?_`<div class="dash-zone-methods d-sm-none">${n.filter(t=>e[t]).map(t=>_`<span>${o(t)} ${d(t).label} <strong>${l(e[t])}</strong></span>`)}</div>`:``}
              </td>
              <td class="num fw-semibold">${e.total?l(e.total):`—`}</td>
              ${n.map(t=>_`<td class="num d-none d-sm-table-cell${e[t]?``:` cell-muted`}">${e[t]?l(e[t]):`—`}</td>`)}
            </tr>`)}
        </tbody>
      </table>`);for(let e of C)e.removeAttribute(`aria-busy`)}v.arrange&&E(r,i,v),await n,i.disposed||(i.cleanup(t(D)),i.every(3e4,T),D())}function E(e,t,n){let a=b(e,`data-action`),o=a.arrange,s=()=>[...n.widgets.querySelectorAll(`:scope > .dash-widget`)],c=e=>n.widgets.querySelector(`:scope > [data-widget="${CSS.escape(e)}"]`),l=JSON.parse(n.widgets.dataset.default),u=null,d=null,f=!1,p=!1;function m(){return s().filter(e=>!e.hidden).map(e=>{let t=e.gridstackNode,n=t=>Number(e.getAttribute(`gs-${t}`));return t?{id:e.dataset.widget,x:t.x,y:t.y,w:t.w,h:t.h}:{id:e.dataset.widget,x:n(`x`),y:n(`y`),w:n(`w`),h:n(`h`)}})}function h(e){let t=new Map(e.map(e=>[e.id,e]));for(let e of s()){let n=t.get(e.dataset.widget);if(e.removeAttribute(`style`),e.className=n?`dash-widget grid-stack-item`:`dash-widget`,e.hidden=!n,n){for(let t of[`x`,`y`,`w`,`h`])e.setAttribute(`gs-${t}`,n[t]);e.style.gridArea=`${n.y+1} / ${n.x+1} / span ${n.h} / span ${n.w}`}else e.removeAttribute(`gs-x`),e.removeAttribute(`gs-y`)}let r=e=>{let n=t.get(e.dataset.widget);return n?n.y*100+n.x:1/0};for(let e of s().sort((e,t)=>r(e)-r(t)))n.widgets.append(e)}function T(){let e=s().filter(e=>e.hidden);n.add.disabled=!e.length,g(n.addMenu,_`${e.map(e=>_`<li><button type="button" class="dropdown-item" data-show="${e.dataset.widget}">${e.dataset.title}</button></li>`)}`)}function E(){f=!0,T()}async function D(e=m()){d=e,o.disabled=!0;let i;try{[{GridStack:i}]=await Promise.all([y(()=>import(`./gridstack-pUm6tdwc.js`),[]),y(()=>Promise.resolve({}),__vite__mapDeps([0]))])}catch(e){o.disabled=!1,r(`Aranjarea nu s-a putut deschide. Reîncarcă pagina și încearcă din nou.`,`danger`),console.error(e);return}if(!t.disposed){for(let e of s()){let t=e.querySelector(`.app-card-head`);v(t,_`<button type="button" class="btn btn-sm btn-outline-secondary dash-widget-hide" data-hide="${e.dataset.widget}" aria-label="Ascunde ${e.dataset.title}">${S(`x`)} Ascunde</button>`)}n.widgets.classList.add(`grid-stack`,`is-arranging`),u=i.init({column:12,cellHeight:C,margin:w,handle:`.app-card-head`,alwaysShowResizeHandle:!0,resizable:{handles:`se`},animate:!1},n.widgets),u.on(`change`,()=>{f=!0}),o.hidden=!0,n.arrange.hidden=!1,T(),a.arrangeSave.focus()}}function O(e){u?.destroy(!1),u=null,n.widgets.removeAttribute(`style`),n.widgets.removeAttribute(`gs-current-row`),n.widgets.className=`dash-widgets`;for(let e of n.widgets.querySelectorAll(`.dash-widget-hide`))e.remove();h(e),f=!1,n.arrange.hidden=!0,o.hidden=!1,o.disabled=!1}function k(e){let t=c(e),r=l.find(t=>t.id===e);t.hidden=!1,t.classList.add(`grid-stack-item`),t.removeAttribute(`style`),t.setAttribute(`gs-w`,r.w),t.setAttribute(`gs-h`,r.h),n.widgets.append(t),u.makeWidget(t,{autoPosition:!0}),E(),t.querySelector(`.dash-widget-hide`).focus({preventScroll:!0}),t.scrollIntoView({block:`nearest`})}function A(e){let t=c(e);u.removeWidget(t,!1),t.removeAttribute(`style`),t.removeAttribute(`gs-x`),t.removeAttribute(`gs-y`),t.classList.remove(`grid-stack-item`),t.hidden=!0,E(),n.add.focus()}async function j(){if(p)return;p=!0;let e=a.arrangeSave;e.disabled=!0;try{let e=await i(`PUT`,`api/dashboard`,{widgets:m()});if(t.disposed)return;O(e.widgets),r(`Aranjarea panoului a fost salvată pentru toți utilizatorii.`),o.focus()}catch(e){r(e.message,`danger`)}finally{p=!1,e.disabled=!1}}async function M(){let e=d;O(l),await D(e),f=!0}let N=e=>()=>{u&&e()};e.addEventListener(`click`,x({"[data-hide]":e=>A(e.dataset.hide),"[data-show]":e=>k(e.dataset.show),'[data-action="arrange"]':()=>D(),'[data-action="arrange-save"]':N(j),'[data-action="arrange-default"]':N(M),'[data-action="arrange-cancel"]':N(()=>{O(d),o.focus()})})),t.guard(()=>u&&f?`Aranjarea panoului nu e salvată. Pleci fără să o salvezi?`:null),t.cleanup(()=>u?.destroy(!1))}export{T as mount};