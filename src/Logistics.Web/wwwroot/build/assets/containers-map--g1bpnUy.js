import{n as e,t}from"./base-map-DvumbIhk.js";import{y as n}from"./format-CpI2snC7.js";import{i as r,n as i}from"./html-Bb3M8mZK.js";import{t as a}from"./main-sBGLa-Az.js";var o=[44.17,28.65],s=e=>e?`${e.slice(8,10)}.${e.slice(5,7)} ${e.slice(11,16)}`:`—`,c=e=>e?` is-${e}`:``,l=t=>e.default.divIcon({className:``,html:String(i`<span class="map-ship${c(t)}">${a(`ship`)}</span>`),iconSize:[30,30],iconAnchor:[15,15],popupAnchor:[0,-14]}),u=e=>i`
  <div class="map-popup">
    <div class="order-card-top">
      <a class="mono fw-medium" href="${n(`containers/${e.number}`)}">${e.number}</a>
      <span class="status-chip${c(e.tone)}"><span class="statusbar-dot" aria-hidden="true"></span>${e.statusTitle}</span>
    </div>
    <div>${e.text}</div>
    <div class="order-meta">${e.origin??`—`} → ${e.destination??`—`}${e.vessel?` · ${e.vessel}`:``}</div>
    <div class="order-meta${e.etaPassed?` text-danger`:``}">ETA ${s(e.eta)}${e.etaPassed?`, a trecut`:``}${e.atSea?` · loc estimat pe drum`:``}</div>
  </div>`;function d(n){let s=t(n,{attribution:`drumuri pe mare: Eurostat SeaRoute`,zoomSnap:1}),c=e.default.layerGroup().addTo(s),d=e.default.layerGroup().addTo(s),f=e.default.layerGroup().addTo(s),p=e.default.control({position:`topright`});p.onAdd=()=>{let t=e.default.DomUtil.create(`div`,`map-legend`);return r(t,i`
      <div><span class="map-ship is-legend is-accent">${a(`ship`)}</span> Pe drum</div>
      <div><span class="map-ship is-legend is-success">${a(`ship`)}</span> Ajuns</div>
      <div><span class="map-ship is-legend">${a(`ship`)}</span> La plecare</div>
      <div><span class="map-legend-line is-traveled"></span> Parcurs</div>
      <div><span class="map-legend-line is-remaining"></span> De parcurs</div>`),t},p.addTo(s);function m(t){c.clearLayers(),d.clearLayers(),f.clearLayers();let n=[],r=0;for(let{geometry:a,properties:o}of t.features){if(a.type===`LineString`){let t=a.coordinates.map(([e,t])=>[t,e]);e.default.polyline(t,{className:`map-sea-route is-${o.kind}`,interactive:!1}).addTo(c),n.push(...t);continue}let[t,s]=a.coordinates;o.kind===`port`?e.default.circleMarker([s,t],{radius:o.destination?6:4,className:`map-port${o.destination?` is-destination`:``}`}).bindTooltip(String(i`${o.name}${o.code?` (${o.code})`:``}`)).addTo(d):(e.default.marker([s,t],{icon:l(o.tone),title:o.number,alt:o.number}).bindPopup(String(u(o))).addTo(f),n.push([s,t]),r++)}return n.length?s.fitBounds(e.default.latLngBounds(n),{padding:[30,30],maxZoom:7}):s.setView(o,5),r}return{map:s,draw:m,destroy:()=>s.remove()}}export{d as createContainersMap};