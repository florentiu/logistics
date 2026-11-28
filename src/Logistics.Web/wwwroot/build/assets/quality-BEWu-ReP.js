import{A as e,E as t,G as n,H as r,I as i,J as a,K as o,L as s,M as c,N as l,O as u,P as d,R as f,S as p,U as m,V as h,W as g,Y as _,Z as v,_t as y,a as b,b as x,c as S,d as C,dt as w,et as T,ft as E,g as D,h as O,ht as k,j as ee,m as A,mt as j,n as M,nt as N,o as P,p as F,pt as te,r as ne,rt as I,s as re,tt as L,ut as R,v as z,x as B}from"./viewport-5CQaWvPj.js";import{C as ie,b as V,c as ae,n as H}from"./layout-DHGXg1Sn.js";function oe(e,t=!1){let n=e[0].index!==null,r=new Set(Object.keys(e[0].attributes)),i=new Set(Object.keys(e[0].morphAttributes)),a={},o={},s=e[0].morphTargetsRelative,c=new S;c.morphTargetsRelative=s;let l=0;for(let u=0;u<e.length;++u){let d=e[u],f=0,p=0;if(n!==(d.index!==null))return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. All geometries must have compatible attributes; make sure index attribute exists among all geometries, or in none of them.`),null;for(let e in d.attributes){if(!r.has(e))return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. All geometries must have compatible attributes; make sure "`+e+`" attribute exists among all geometries, or in none of them.`),null;a[e]===void 0&&(a[e]=[]),a[e].push(d.attributes[e]),f++}if(f!==r.size)return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. Make sure all geometries have the same number of attributes.`),null;if(s!==d.morphTargetsRelative)return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. .morphTargetsRelative must be consistent throughout all geometries.`),null;for(let t in d.morphAttributes){if(!i.has(t))return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`.  .morphAttributes must be consistent throughout all geometries.`),null;if(d.morphAttributes[t].length!==e[0].morphAttributes[t].length)return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. All geometries must have the same number of morph targets for the "`+t+`" morph attribute.`),null;o[t]===void 0&&(o[t]=[]),o[t].push(d.morphAttributes[t]),p++}if(p!==i.size)return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. Make sure all geometries have the same number of morph attributes.`),null;if(t){let e;if(n)e=d.index.count;else if(d.attributes.position!==void 0)e=d.attributes.position.count;else return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed with geometry at index `+u+`. The geometry must have either an index or a position attribute`),null;c.addGroup(l,e,u),l+=e}}if(n){let t=0,n=[];for(let r=0;r<e.length;++r){let i=e[r].index;for(let e=0;e<i.count;++e)n.push(i.getX(e)+t);t+=e[r].attributes.position.count}c.setIndex(n)}for(let e in a){let t=se(a[e]);if(!t)return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed while trying to merge the `+e+` attribute.`),null;c.setAttribute(e,t)}for(let e in o){let t=o[e][0].length;if(t!==0){c.morphAttributes=c.morphAttributes||{},c.morphAttributes[e]=[];for(let n=0;n<t;++n){let t=[];for(let r=0;r<o[e].length;++r)t.push(o[e][r][n]);let r=se(t);if(!r)return console.error(`THREE.BufferGeometryUtils: .mergeGeometries() failed while trying to merge the `+e+` morphAttribute.`),null;c.morphAttributes[e].push(r)}}}return c}function se(e){let t,n,r,i=-1,a=0;for(let o=0;o<e.length;++o){let s=e[o];if(t===void 0&&(t=s.array.constructor),t!==s.array.constructor)return console.error(`THREE.BufferGeometryUtils: .mergeAttributes() failed. BufferAttribute.array must be of consistent array types across matching attributes.`),null;if(n===void 0&&(n=s.itemSize),n!==s.itemSize)return console.error(`THREE.BufferGeometryUtils: .mergeAttributes() failed. BufferAttribute.itemSize must be consistent across matching attributes.`),null;if(r===void 0&&(r=s.normalized),r!==s.normalized)return console.error(`THREE.BufferGeometryUtils: .mergeAttributes() failed. BufferAttribute.normalized must be consistent across matching attributes.`),null;if(i===-1&&(i=s.gpuType),i!==s.gpuType)return console.error(`THREE.BufferGeometryUtils: .mergeAttributes() failed. BufferAttribute.gpuType must be consistent across matching attributes.`),null;a+=s.count*n}let o=new t(a),s=new re(o,n,r),c=0;for(let t=0;t<e.length;++t){let r=e[t];if(r.isInterleavedBufferAttribute){let e=c/n;for(let t=0,i=r.count;t<i;t++)for(let i=0;i<n;i++){let n=r.getComponent(t,i);s.setComponent(t+e,i,n)}}else o.set(r.array,c);c+=r.count*n}return i!==void 0&&(s.gpuType=i),s}var ce=`/build/assets/cardboard-color-CGzjj8o7.webp`,le=`/build/assets/cardboard-normal-jPJqSF5A.webp`,ue=`/build/assets/cardboard-orm-X9jv5UYD.webp`,de=`/build/assets/ceiling-ao-DCdBegiD.webp`,fe=`/build/assets/concrete-color-Cm-X7OkE.webp`,pe=`/build/assets/concrete-normal-D4qQGGBC.webp`,me=`/build/assets/concrete-orm-DRGp-Qpf.webp`,he=`data:image/webp;base64,UklGRnACAABXRUJQVlA4IGQCAABwOgCdASoAAgACPjEYjESiIaEQBAAgAwS0t3C7raT2AAACs3a8XJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe+2TkPfbJyHvtk5D32ych77ZOQ99snIe9IAD+/3/v//+BO//wJ3/+BO/8Cd/8O40xktAAHdxeLcgSXdVBxz6+G9+MI9Lhhu5Wg6RnQH2hpwMmhkvNRoEJ0065AhkM8Wv78y9dVoKIh1CDLG1CmwIJK6h1DZbhu4Q2ORg5rCe9nSSsBCwYbvt3hUqBKcd3FpUdUQADyxc4XVCF6a0CvqEAAAA=`,ge=`/build/assets/paint-color-qEYo_VpZ.webp`,_e=`/build/assets/paint-orm-B3jrLiYI.webp`,ve=`/build/assets/pallet-block-color-rPrgTj_r.webp`,ye=`/build/assets/pallet-block-normal-CuTegnhB.webp`,U=`/build/assets/pallet-block-orm-BHWaPllL.webp`,W=`/build/assets/pallet-wood-color-_Olp3TQj.webp`,G=`/build/assets/pallet-wood-normal-Bo-Z_6HS.webp`,K=`/build/assets/pallet-wood-orm-BhUEyv3k.webp`,be=`/build/assets/plastic-orm-BX3O0Xd9.webp`,xe=`/build/assets/plinth-color-Br2ZSStn.webp`,Se=`/build/assets/plinth-normal-C5m1s3T6.webp`,Ce=`/build/assets/plinth-orm-DIaXnUyT.webp`,we=`/build/assets/rubber-color-Ba3YjEUx.webp`,q=`/build/assets/rubber-normal-BSfzValR.webp`,J=`/build/assets/rubber-orm-DL-QPRnD.webp`,Te=`/build/assets/tread-plate-color-B2EGU93X.webp`,Ee=`/build/assets/tread-plate-normal-DskiOKKo.webp`,De=`/build/assets/tread-plate-orm-POPTQRTV.webp`,Oe=`/build/assets/wall-panel-normal-BETVHZ2J.webp`;function ke(e,t,n){let r=new A(e,t,n);return r.colorSpace=L,r.generateMipmaps=!0,r.minFilter=c,r.magFilter=ee,r.needsUpdate=!0,r}function Ae(){let e=new Uint8Array(256);for(let t=0;t<64;t++){let n=218+Math.round(35*Math.cos((t+.5)*Math.PI/4));e.set([n,n+1,n+2,255],t*4)}return ke(e,1,64)}function je(e){return()=>{e=e+1831565813|0;let t=Math.imul(e^e>>>15,1|e);return t=t+Math.imul(t^t>>>7,61|t)^t,((t^t>>>14)>>>0)/4294967296}}var Me=[250,249,244],Ne=[28,28,30],Pe=[112,112,116];function Fe(){let e=new Uint8Array(98304),t=je(109537),n=(t,n,r,i,[a,o,s])=>{for(let c=Math.max(0,Math.round(n));c<Math.min(128,Math.round(i));c++)for(let n=Math.max(0,Math.round(t));n<Math.min(192,Math.round(r));n++)e.set([a,o,s,255],(c*192+n)*4)},r=(e,t)=>[128*(1-t),128*(1-e)];n(0,0,192,128,Me);for(let[e,[i,a]]of[[0,[.33,.39]],[1,[.43,.49]],[2,[.53,.59]]]){let[o,s]=r(i,a),c=192*.07,l=192*(e===0?.78:.62);for(;c<l;){let e=192*(.04+t()*.09);n(c,o,Math.min(l,c+e),s,Pe),c+=e+192*.025}}let[i,a]=r(.64,.9),o=192*.07,s=!0;for(;o<178.56;){let e=1+Math.floor(t()*4);s&&n(o,i,Math.min(178.56,o+e),a,Ne),o+=e,s=!s}let[c,l]=r(.92,.97);return n(192*.2,c,192*.8,l,Pe),ke(e,192,128)}var Ie=[36,34,32];function Le(){let e=je(29157),t=new Float32Array(65536);for(let n=0;n<9;n++){let n=e()*256,r=4+e()*4,i=.12+e()*.16,a=e()*Math.PI*2,o=1+Math.floor(e()*3),s=(e()-.5)*8;for(let e=0;e<256;e++){let c=e/256*Math.PI*2,l=.5+.5*Math.sin(o*c+a),u=n+s*Math.sin(c+a);for(let n=-Math.ceil(r)-2;n<=Math.ceil(r)+2;n++){let a=((Math.round(u)+n)%256+256)%256,o=Math.min(1,Math.max(0,1-(Math.abs(n)-r)/2));t[a*256+e]=Math.min(.5,t[a*256+e]+i*l*o)}}}let n=new Uint8Array(262144);for(let e=0;e<t.length;e++)n.set([...Ie,Math.round(t[e]*255)],e*4);return ke(n,256,256)}var Re=new Set([`planar`,`grain`]),ze=`#include <uv_vertex>`,Be=`
  vec2 surfaceUv;
  {
    #ifdef USE_INSTANCING
      // piesa e un cub de 1 m scalat: mărimea ei e în matricea instanței
      vec3 size = vec3( length( instanceMatrix[ 0 ].xyz ), length( instanceMatrix[ 1 ].xyz ), length( instanceMatrix[ 2 ].xyz ) );
      // altă porțiune a texturii pe fiecare piesă, după locul ei (aceeași la fiecare desenare)
      vec3 place = instanceMatrix[ 3 ].xyz;
      vec2 shift = fract( sin( vec2( dot( place, vec3( 12.9898, 78.233, 37.719 ) ), dot( place, vec3( 39.346, 11.135, 83.155 ) ) ) ) * 43758.5453 ) * 16.0;
    #else
      vec3 size = vec3( 1.0 );
      vec2 shift = vec2( 0.0 );
    #endif
    vec3 at = position * size;
    vec3 facing = abs( normal );
    vec2 extent;
    if ( facing.y >= facing.x && facing.y >= facing.z ) {
      surfaceUv = at.xz;
      extent = size.xz;
    } else if ( facing.x >= facing.z ) {
      surfaceUv = at.zy;
      extent = size.zy;
    } else {
      surfaceUv = at.xy;
      extent = size.xy;
    }
    #ifdef SURFACE_GRAIN
      if ( extent.x > extent.y ) surfaceUv = surfaceUv.yx;
    #endif
    surfaceUv += shift;
  }
`;function Ve(e,t){if(!Re.has(t))throw Error(`Proiecție necunoscută: ${t}`);if(!e.includes(ze))throw Error(`Shaderul nu are ${ze}: three.js s-a schimbat`);let n=t===`grain`?`#define SURFACE_GRAIN 1
`:``;return e.replace(ze,`${n}${Be}\n#define uv surfaceUv\n${ze}\n#undef uv`)}var He=class extends m{constructor(e,{projection:t=`planar`}={}){if(super(e),!Re.has(t))throw Error(`Proiecție necunoscută: ${t}`);this.projection=t}onBeforeCompile(e){e.vertexShader=Ve(e.vertexShader,this.projection)}customProgramCacheKey(){return`surface:${this.projection}`}copy(e){return super.copy(e),this.projection=e.projection??`planar`,this}},Ue={maps:{map:`paint-color`,roughnessMap:`paint-orm`},tile:1,projection:`planar`,look:{roughness:1,metalness:0,envMapIntensity:1},source:`https://ambientcg.com/a/Metal029`,license:`CC0`},We={concrete:{maps:{map:`concrete-color`,normalMap:`concrete-normal`,roughnessMap:`concrete-orm`,aoMap:`concrete-orm`},tile:6,projection:`planar`,look:{roughness:1,metalness:0,normalScale:.5,aoMapIntensity:.6,envMapIntensity:.6},source:`https://ambientcg.com/a/Concrete042A`,license:`CC0`},tireMarks:{maps:{map:Le},tile:4,projection:`planar`,look:{roughness:.95,metalness:0,envMapIntensity:.4}},paint:{...Ue,tint:!0},rackBlue:{...Ue,look:{...Ue.look,color:ie.gentianBlue}},rackOrange:{...Ue,look:{...Ue.look,color:ie.pureOrange}},wallPanel:{maps:{normalMap:`wall-panel-normal`},tile:2,projection:`planar`,tint:!0,look:{roughness:.62,metalness:0,normalScale:.55,envMapIntensity:.8},source:`https://polyhaven.com/a/box_profile_metal_sheet`,license:`CC0`},roofPanel:{maps:{normalMap:`wall-panel-normal`,aoMap:`ceiling-ao`},tile:2,projection:`planar`,tint:!0,look:{roughness:.9,metalness:0,normalScale:.8,aoMapIntensity:.7,envMapIntensity:.6},source:`https://polyhaven.com/a/box_profile_metal_sheet`,license:`CC0`},plinth:{maps:{map:`plinth-color`,normalMap:`plinth-normal`,roughnessMap:`plinth-orm`},tile:2,projection:`planar`,look:{roughness:1,metalness:0,normalScale:.6,envMapIntensity:.5},source:`https://ambientcg.com/a/Concrete034`,license:`CC0`},aluminium:{maps:{normalMap:`lamp-housing-normal`},tile:.24,projection:`planar`,look:{color:13225684,roughness:.38,metalness:1,normalScale:.65,envMapIntensity:1},source:`https://ambientcg.com/a/Metal050B`,license:`CC0`},diffuser:{maps:{map:Ae},projection:`face`,tint:!0,look:{}},cardboard:{maps:{map:`cardboard-color`,normalMap:`cardboard-normal`,roughnessMap:`cardboard-orm`},tile:.5,projection:`planar`,look:{roughness:1,metalness:0,normalScale:.6,envMapIntensity:.5},source:`https://ambientcg.com/a/Cardboard002`,license:`CC0`},tape:{projection:`face`,look:{color:11044700,roughness:.28,metalness:0,envMapIntensity:1}},label:{maps:{map:Fe},projection:`face`,tint:!0,look:{roughness:.7,metalness:0,envMapIntensity:.5}},palletWood:{maps:{map:`pallet-wood-color`,normalMap:`pallet-wood-normal`,roughnessMap:`pallet-wood-orm`},tile:1,projection:`grain`,look:{roughness:1,metalness:0,normalScale:.8,envMapIntensity:.4},source:`https://ambientcg.com/a/Wood046`,license:`CC0`},palletBlock:{maps:{map:`pallet-block-color`,normalMap:`pallet-block-normal`,roughnessMap:`pallet-block-orm`},tile:.5,projection:`planar`,look:{roughness:1,metalness:0,normalScale:.8,envMapIntensity:.4},source:`https://ambientcg.com/a/Chipboard005`,license:`CC0`},treadPlate:{maps:{map:`tread-plate-color`,normalMap:`tread-plate-normal`,roughnessMap:`tread-plate-orm`,metalnessMap:`tread-plate-orm`},tile:.5,projection:`planar`,look:{roughness:1,metalness:1,normalScale:1,envMapIntensity:1},source:`https://ambientcg.com/a/DiamondPlate001`,license:`CC0`},rubber:{maps:{map:`rubber-color`,normalMap:`rubber-normal`,roughnessMap:`rubber-orm`},tile:.5,projection:`planar`,look:{roughness:1,metalness:0,normalScale:.7,envMapIntensity:.4},source:`https://ambientcg.com/a/Rubber004`,license:`CC0`},plastic:{maps:{roughnessMap:`plastic-orm`},tile:1,projection:`planar`,tint:!0,look:{roughness:1,metalness:0,envMapIntensity:.8},source:`https://ambientcg.com/a/Plastic013A`,license:`CC0`},glass:{projection:`face`,tint:!0,look:{roughness:.05,metalness:0,envMapIntensity:1.5}}};function Ge(e,t){let{projection:n}=We[e];return n===`face`?new m(t):new He(t,{projection:n})}var Ke=[`map`,`normalMap`,`roughnessMap`,`metalnessMap`,`aoMap`],qe=[`roughness`,`metalness`,`aoMapIntensity`,`envMapIntensity`],Je=new C(16777215),Ye=e=>new URL(Object.assign({"../textures/cardboard-color.webp":ce,"../textures/cardboard-normal.webp":le,"../textures/cardboard-orm.webp":ue,"../textures/ceiling-ao.webp":de,"../textures/concrete-color.webp":fe,"../textures/concrete-normal.webp":pe,"../textures/concrete-orm.webp":me,"../textures/lamp-housing-normal.webp":he,"../textures/paint-color.webp":ge,"../textures/paint-orm.webp":_e,"../textures/pallet-block-color.webp":ve,"../textures/pallet-block-normal.webp":ye,"../textures/pallet-block-orm.webp":U,"../textures/pallet-wood-color.webp":W,"../textures/pallet-wood-normal.webp":G,"../textures/pallet-wood-orm.webp":K,"../textures/plastic-orm.webp":be,"../textures/plinth-color.webp":xe,"../textures/plinth-normal.webp":Se,"../textures/plinth-orm.webp":Ce,"../textures/rubber-color.webp":we,"../textures/rubber-normal.webp":q,"../textures/rubber-orm.webp":J,"../textures/tread-plate-color.webp":Te,"../textures/tread-plate-normal.webp":Ee,"../textures/tread-plate-orm.webp":De,"../textures/wall-panel-normal.webp":Oe})[`../textures/${e}.webp`],import.meta.url).href;function Xe(e){let t={color:e.color.clone(),normalScale:e.normalScale?.clone()};for(let n of qe)n in e&&(t[n]=e[n]);return t}function Ze({anisotropy:e=1,onChange:t=null}={}){let n=new R,r=new Map,i=new Map,a=!1,o=!1;function s(t,i,a){let s=typeof t==`function`?t:`${t}@${a}`,c=r.get(s);return c||(typeof t==`function`?c={texture:t(),ready:!0}:(c={texture:null,ready:!1},c.texture=n.load(Ye(t),()=>{o||(c.ready=!0,u())}),c.texture.colorSpace=i===`map`?L:``),a&&(c.texture.wrapS=c.texture.wrapT=T,c.texture.repeat.setScalar(1/a)),c.texture.anisotropy=e,r.set(s,c),c)}function c(e){let t={},n=!0;for(let[r,i]of Object.entries(e.maps??{})){let a=s(i,r,e.tile);t[r]=a.texture,n&&=a.ready}return n?t:null}function l(e,t){let n=We[t.name],r=a?c(n):null,i=r?`textured`:`cad`;if(t.look===i)return;t.look=i;let{cad:o}=t;for(let t of Ke)t in e&&(e[t]=r?.[t]??null);let s=r?n.look:o;for(let t of qe)t in e&&s[t]!==void 0&&(e[t]=s[t]);e.normalScale&&(r&&n.look.normalScale!==void 0?e.normalScale.setScalar(n.look.normalScale):o.normalScale&&e.normalScale.copy(o.normalScale)),!r||n.tint?e.color.copy(o.color):e.color.set(n.look.color??Je),e.needsUpdate=!0}function u(){for(let[e,t]of i)l(e,t);t?.()}return{attach(e,t){if(!We[t])throw Error(`Suprafață necunoscută: ${t}`);let n={name:t,cad:Xe(e),look:`cad`};i.set(e,n),l(e,n)},detach(e){i.delete(e)},surfaceOf(e){return i.get(e)?.name??null},get textured(){return a},setTextured(e){a=e,u()},dispose(){o=!0;for(let{texture:e}of r.values())e.dispose();r.clear(),i.clear()}}}var Qe=.3,$e={ground:-70,shadow:-60,slab:-50,fill:-40,wear:-30,mark:-20,plate:-10};function et(e){return e.transparent=!1,e.blending=5,e.blendSrc=204,e.blendDst=205,e.blendSrcAlpha=201,e.blendDstAlpha=205,e}function tt(e){return e.depthTest=!1,e.depthWrite=!1,et(e)}var Y=e=>Math.round(e*1e4)/1e4;function nt(e=null){let t=new Map,n=new Map,r=new Set;function i(t,n){if(!n)return new m(t);let r=Ge(n,t);return e?.attach(r,n),r}function o(e,t,n){let r=e.get(t);return r===void 0&&(r=n(),e.set(t,r)),r}let c=(e,n,r)=>o(t,`box:${Y(e)}:${Y(n)}:${Y(r)}`,()=>new P(e,n,r)),u=(e,n,r,i=12,a=`y`)=>o(t,`cyl:${Y(e)}:${Y(n)}:${Y(r)}:${i}:${a}`,()=>{let t=new F(e,n,r,i);return a===`z`&&t.rotateX(Math.PI/2),t}),d=(e,n)=>o(t,`floor:${Y(e)}:${Y(n)}`,()=>new a(e,n).rotateX(-Math.PI/2));function p(e,{roughness:t=.85,metalness:a=.06,transparent:s=!1,opacity:c=1,emissive:l=!1,emissiveIntensity:u=.75,side:d=0,depthWrite:f=!s,edges:p=1,live:m=!1,surface:h=null,onFloor:g=!1}={}){let _=()=>{let n=i({color:e,roughness:t,metalness:a,transparent:s,opacity:c,side:d,depthWrite:f,emissive:l?e:0,emissiveIntensity:l?u:1},h);return p!==1&&(n.userData.edges=p),g?tt(n):n};if(m){let e=_();return r.add(e),e}let v=[e,t,a,s,c,l,u,d,f,p,h,g].join(`:`);return o(n,v,_)}let h=e=>o(n,`flat:${e}`,()=>new f({color:e})),g=(e,{opacity:t=1}={})=>o(n,`floor:${e}:${t}`,()=>tt(new f({color:e,opacity:t}))),_=()=>o(n,`floor-text`,()=>new f({transparent:!0,depthWrite:!1,polygonOffset:!0,polygonOffsetFactor:-1,polygonOffsetUnits:-4})),v=(t,r)=>o(n,`glow:${t}:${r}`,()=>{let n=new f({color:new C().setScalar(t)});return e?.attach(n,r),n});function y(e,t,{edges:n,surface:r,castShadow:i=!0,receiveShadow:a=!0}={}){let o=t instanceof l?t:p(t,{edges:n,surface:r});n!==void 0&&(o.userData.edges=n);let c=new s(e,o);return c.castShadow=i&&!o.transparent,c.receiveShadow=a,c}function b(){for(let e of t.values())e.dispose();for(let t of[...n.values(),...r])e?.detach(t),t.dispose();t.clear(),n.clear(),r.clear()}return{box:c,cylinder:u,floorPlane:d,material:p,flat:h,floorPaint:g,floorText:_,glow:v,mesh:y,dispose:b}}function rt(e){e.updateMatrixWorld(!0);let t=new i().copy(e.matrixWorld).invert(),n=new Map,r=[];(function e(a){for(let o of a.children)if(!o.userData.live){if(o.isMesh&&!o.isInstancedMesh&&o.geometry&&!Array.isArray(o.material)){let e=`${o.material.uuid}:${o.castShadow}:${o.receiveShadow}:${o.renderOrder}:${+!!o.geometry.index}`,a=n.get(e);a||(a={material:o.material,castShadow:o.castShadow,receiveShadow:o.receiveShadow,renderOrder:o.renderOrder,parts:[]},n.set(e,a)),a.parts.push(o.geometry.clone().applyMatrix4(new i().multiplyMatrices(t,o.matrixWorld))),r.push(o)}e(o)}})(e);for(let e of r)e.removeFromParent();(function e(t){for(let n of[...t.children])e(n),n.type===`Group`&&n.children.length===0&&!n.userData.live&&n.removeFromParent()})(e);for(let t of n.values()){let n=oe(t.parts,!1);for(let e of t.parts)e.dispose();if(!n)continue;n.userData.baked=!0;let r=new s(n,t.material);r.castShadow=t.castShadow,r.receiveShadow=t.receiveShadow,r.renderOrder=t.renderOrder,e.add(r)}return e}function it(e){e.removeFromParent(),e.traverse(e=>{(e.geometry?.userData.baked||e.geometry?.userData.owned)&&e.geometry.dispose();for(let t of[e.material??[]].flat())t.userData.owned&&t.dispose();e.isInstancedMesh&&e.dispose()})}function at(e){e.geometry&&(e.geometry.userData.owned=!0);for(let t of[e.material??[]].flat())t.userData.owned=!0;return e}function ot(e){let t=new B,n=(e,n,r,i=0)=>{e.position.set(n,r,i),t.add(e)},r=(t,n,r,i,a)=>e.mesh(e.box(t,n,r),i,a),i=e.material(V.glass,{roughness:.15,metalness:.2,surface:`glass`});n(r(2.25,2.45,2.66,V.cabBlue,{surface:`paint`}),1.15,1.25),n(r(1.5,.45,2.5,V.cabBlue,{surface:`paint`}),.8,2.7),n(r(.06,.92,2.34,i),2.29,1.72);for(let e of[-1.34,1.34])n(r(1.15,.85,.05,i),1.45,1.72,e);n(r(.08,.72,1.75,V.cabTrim,{surface:`plastic`}),2.29,.72);for(let e of[-.98,.98])n(r(.08,.22,.38,V.headlight),2.29,.56,e);return n(r(.32,.36,2.74,V.cabTrim,{surface:`plastic`}),2.25,.16),t}var st=1.2,ct=1.38,lt=245*Math.PI/180,ut=.52;function dt(e,{gantry:t=!1,gripper:n={x:.96,z:.78}}={}){let r=new B,i=new B,a={type:`truck`};r.userData={entity:a};let o=(e,t,n,r,i=0)=>(t.position.set(n,r,i),e.add(t),t),s=(t,n,r,i,a)=>e.mesh(e.box(t,n,r),i,a),c={surface:`plastic`};o(i,s(8.5,.28,2.2,V.steelDark,{surface:`paint`}),4.35,.88),o(i,s(.18,.24,2.75,V.steelLight,{surface:`paint`}),-.02,.65);for(let e of[-1.08,1.08])o(i,s(.06,.12,.32,V.red,{surface:`plastic`}),-.1,.65,e);o(i,s(6.08,.16,2.86,V.trailerFloor,{surface:`treadPlate`}),3.04,1.1199999999999999),o(i,s(6.08,.1,2.86,V.trailerWhite,c),3.04,4.05),o(i,s(.1,2.84,2.86,V.trailerWhite,c),6.03,2.6),o(i,s(6.08,2.84,.08,V.trailerWhite,c),3.04,2.6,-1.39);for(let e of[-1.37,1.37])o(i,s(.12,2.84,.12,V.steelLight,{surface:`aluminium`}),.06,2.6,e);o(i,s(.12,.12,2.86,V.steelLight,{surface:`aluminium`}),.06,3.96);let l=s(5.88,2.68,.04,e.material(V.glass,{transparent:!0,opacity:.15,roughness:.15,metalness:.1}),{castShadow:!1,receiveShadow:!1});l.userData.live=!0,o(r,l,3.04,2.6,1.39);let u=s(6.08,2.84,.08,V.trailerWhite,c);u.userData.live=!0,u.visible=!1,o(r,u,3.04,2.6,1.39);let d=e=>{let t=new B;t.userData.live=!0,t.position.set(0,2.58,e*1.39);let n=s(.08,2.74,ct,V.trailerWhite,c);n.position.z=-e*(ct/2);let i=s(.05,1.8,.05,V.steelDark,{surface:`paint`});return i.position.set(-.06,0,-e*(ct/2-.18)),n.add(i),t.add(n),r.add(t),t},f={left:d(-1),right:d(1)},p=ot(e);p.position.set(6.3,1.02,0),i.add(p);let m=[];for(let t of[1.35,2.65,7.65])for(let n of[-1.24,1.24]){let i=new B;i.userData.live=!0,i.position.set(t,ut,n),i.add(e.mesh(e.cylinder(ut,ut,.34,20,`z`),V.tire,{surface:`rubber`})),i.add(e.mesh(e.cylinder(.28,.28,.37,12,`z`),V.rim,{surface:`aluminium`})),i.add(e.mesh(e.box(.46,.06,.39),V.steelDark,{edges:0,surface:`paint`})),r.add(i),m.push(i)}let h=new B;h.userData.live=!0,r.add(h);let g=null;if(t){for(let e of[-1.22,1.22])o(i,s(5.55,.08,.08,V.steelDark,{surface:`paint`}),3.05,3.92,e);let t=new B;t.userData.live=!0,t.position.set(.78,3.82,0),t.add(s(.2,.14,2.58,V.accentYellow,{surface:`paint`}));let a=new B;a.position.y=-.1,a.add(s(.32,.16,.34,V.steelDark,{surface:`paint`})),t.add(a);let c=s(.1,1,.1,V.steelLight,{surface:`aluminium`});c.position.y=-.25,a.add(c);let l=new B;l.position.y=-.35,l.add(s(n.x*.82,.08,n.z*.82,V.accentOrange,{surface:`paint`}));for(let[t,n]of[[-.28,-.22],[.28,-.22],[-.28,.22],[.28,.22]])o(l,e.mesh(e.cylinder(.06,.07,.06,10),V.tire,{edges:0,surface:`rubber`}),t,-.06,n);let u=new B;l.add(u),a.add(l),r.add(t),g={bridge:t,trolley:a,mast:c,grip:l,carry:u}}return r.add(rt(i)),{group:r,cargo:h,entity:a,floor:st,setDoors(e){f.left.rotation.y=-e*lt,f.right.rotation.y=e*lt,M(r)},setCutaway(e){l.visible=e,u.visible=!e,M(r)},roll(e){for(let t of m)t.rotation.z-=e/ut;M(r)},setGantry({x:e,z:t,extend:n},i=.41){if(!g)return;g.bridge.position.x=e,g.trolley.position.z=t;let a=.28+n*1.34;g.grip.position.y=-a,g.mast.scale.y=Math.max(.15,a),g.mast.position.y=-a/2,g.carry.position.y=-(.08+i),M(r)},get carry(){return g?.carry??null}}}var ft=new P(1,1,1),pt=new z(ft,15),mt=new i,X=new i,ht=new i,gt=new i,_t=new C,vt=new k(0,1,0),yt=new k,bt=new k,Z=.022,xt=H.h-3*Z,St=2;function Ct(e,t){return t.makeRotationAxis(vt,e.angle).setPosition(e.x,e.y,e.z)}function Q(e,t,n,r,i,a,o){return ht.makeTranslation(t,n,r),gt.makeScale(i,a,o),mt.multiplyMatrices(e,ht).multiply(gt)}function wt(t,n){let r=pt.attributes.position,i=new Float32Array(t.length*r.count*3),a=0;for(let e of t)for(let t=0;t<r.count;t++)yt.fromBufferAttribute(r,t).applyMatrix4(e),i[a++]=yt.x,i[a++]=yt.y,i[a++]=yt.z;let o=new S;return o.setAttribute(`position`,new re(i,3)),o.userData.owned=!0,new e(o,n)}function Tt(e,t){if(t==null)return e;let n=Math.min(1,Math.max(0,t));return e.length>1?e.slice(0,Math.max(1,Math.ceil(e.length*n-1e-9))):e.map(e=>({...e,h:e.h*Math.max(.15,n)}))}function Et(e,t,{w:n,d:r}){let i=Math.min(.145,n*.18),a=Math.min(.145,n*.18),o=Math.min(.1,r*.12),s=[-1,0,1].map(t=>e+t*(n/2-a/2)),c=[-1,0,1].map(e=>t+e*(r/2-o/2));return{boards:[...[0,1,2,3,4].map(a=>[e-n/2+i/2+a*(n-i)/4,H.h-Z/2,t,i,Z,r]),...c.map(t=>[e,Z+xt+Z/2,t,n,Z,o]),...s.map(e=>[e,Z/2,t,a,Z,r])],blocks:s.flatMap(e=>c.map(t=>[e,Z+xt/2,t,a,xt,o]))}}var Dt={castShadow:!1,receiveShadow:!1};function $(e,n,{castShadow:r=!0,receiveShadow:i=!0}={}){let a=new t(ft,e,n);return a.castShadow=r&&!e.transparent,a.receiveShadow=i,a}function Ot(){let e=new B,t=new B,n=new B;return n.visible=!1,e.add(t,n),{group:e,near:t,far:n,box:new b}}function kt(e,t,n){e.instanceMatrix.needsUpdate=!0,e.computeBoundingSphere(),e.computeBoundingBox(),t.box.union(e.boundingBox),n.add(e)}function At(e,t){let n=(n,r,i=null)=>{let a={color:n,roughness:r,metalness:n===V.boxKraft?.04:0,transparent:e,opacity:e?.12:1,depthWrite:!e};if(!i)return new m(a);let o=Ge(i,a);return t?.attach(o,i),o};return{body:n(V.boxKraft,.88,`cardboard`),tape:n(V.boxTape,.9,`tape`),label:n(V.label,.8,`label`),stripe:n(16777215,.55),board:n(V.palletBoard,.92,`palletWood`),block:n(V.palletBlock,.95,`palletBlock`)}}function jt(e=null){let t=new B,n={normal:At(!1,e),dim:At(!0,e)},r={volume:new f({color:V.red,transparent:!0,opacity:.16,depthWrite:!1}),edges:new u({color:V.red})},i=new f({shadowSide:0}),a=new B;t.add(a);let o=[];function s(e,t,n){let r=e.flatMap(({slot:e,color:t,fill:n})=>Tt(ae(e),n).map(n=>({slot:e,color:t,piece:n})));if(r.length===0)return;let i=$(t.body,r.length),a=$(t.tape,r.length,Dt),o=$(t.label,r.length*2,Dt),s=$(t.stripe,r.length*2,Dt);r.forEach(({slot:e,color:t,piece:n},r)=>{let{x:c,y:l,z:u,w:d,h:f,d:p}=n;Ct(e,X),i.setMatrixAt(r,Q(X,c,l+f/2,u,d,f,p)),a.setMatrixAt(r,Q(X,c,l+f+.005,u,d+.008,.015,Math.min(.14,p*.3)));let m=Math.min(.28,d*.45),h=Math.min(.22,f*.35),g=h*3/11,_=l+f-Math.min(.18,f*.22),v=c+d/2-Math.min(.14,d*.15)-m/2;_t.setHex(t??V.unassigned),[1,-1].forEach((e,t)=>{o.setMatrixAt(r*2+t,Q(X,v,_-h/2,u+e*(p/2+.006),m,h,.012)),s.setMatrixAt(r*2+t,Q(X,v,_-g/2,u+e*(p/2+.008),m,g,.016)),s.setColorAt(r*2+t,_t)})});for(let e of[i,o,s])kt(e,n,n.group);kt(a,n,n.near),s.instanceColor.needsUpdate=!0,c(r.filter(({piece:e})=>e.pallet),t,n)}function c(e,t,n){if(e.length===0)return;let r=e.map(({slot:e,piece:t})=>({slot:e,piece:t,...Et(t.x,t.z,t.pallet)})),a=$(t.board,r.reduce((e,t)=>e+t.boards.length,0),{castShadow:!1}),o=$(t.block,r.reduce((e,t)=>e+t.blocks.length,0),{castShadow:!1}),s=$(t.block,r.length,{castShadow:!1}),c=t.block.transparent?null:$(i,r.length,{receiveShadow:!1});c?.layers.set(1);let l=0,u=0;r.forEach(({slot:e,piece:t,boards:n,blocks:r},i)=>{Ct(e,X);for(let[e,t,r,i,o,s]of n)a.setMatrixAt(l++,Q(X,e,t,r,i,o,s));for(let[e,t,n,i,a,s]of r)o.setMatrixAt(u++,Q(X,e,t,n,i,a,s));let d=Q(X,t.x,H.h/2,t.z,t.pallet.w,H.h,t.pallet.d);s.setMatrixAt(i,d),c?.setMatrixAt(i,d)}),kt(a,n,n.near),kt(o,n,n.near),kt(s,n,n.far),c&&kt(c,n,n.group)}function l(e){if(e.length===0)return;let t=$(r.volume,e.length,Dt),n=[];e.forEach((e,r)=>{Ct(e,X);let i=Math.max(.2,e.clearance-.12);t.setMatrixAt(r,Q(X,0,i/2+.02,0,e.width-.16,i,e.depth+.04)),n.push(mt.clone())}),t.instanceMatrix.needsUpdate=!0,t.computeBoundingSphere(),a.add(t,wt(n,r.edges))}return{group:t,cartonMaterial:n.normal.body,set(e,r,i=null){it(a),a=new B,t.add(a);let c=new Map;for(let t of e){c.has(t.slot.rack)||c.set(t.slot.rack,{shown:[],faded:[]});let e=c.get(t.slot.rack);(!i||i.has(t.slot.code)?e.shown:e.faded).push(t)}o=[...c.values()].map(({shown:e,faded:t})=>{let r=Ot();return s(e,n.normal,r),s(t,n.dim,r),a.add(r.group),r}),l(i?r.filter(e=>i.has(e.code)):r)},update(e,t){let n=d.degToRad(e.getEffectiveFOV()),r=xt*t/(2*Math.tan(n/2)*St);e.getWorldPosition(bt);for(let e of o){let t=e.box.distanceToPoint(bt)<=r;e.near.visible=t,e.far.visible=!t}},dispose(){it(t);for(let t of[n.normal,n.dim,r])for(let n of Object.values(t))e?.detach(n),n.dispose();i.dispose()}}}var Mt=class{constructor(){this.isPass=!0,this.enabled=!0,this.needsSwap=!0,this.clear=!1,this.renderToScreen=!1}setSize(){}render(){console.error(`THREE.Pass: .render() must be implemented in derived pass.`)}dispose(){}},Nt=new o(-1,1,1,-1,0,1),Pt=new class extends S{constructor(){super(),this.setAttribute(`position`,new x([-1,3,0,-1,-1,0,3,-1,0],3)),this.setAttribute(`uv`,new x([0,2,0,0,2,0],2))}},Ft=class{constructor(e){this._mesh=new s(Pt,e)}dispose(){this._mesh.geometry.dispose()}render(e){e.render(this._mesh,Nt)}get material(){return this._mesh.material}set material(e){this._mesh.material=e}},It={name:`GTAOShader`,defines:{PERSPECTIVE_CAMERA:1,SAMPLES:16,NORMAL_VECTOR_TYPE:1,SCREEN_SPACE_RADIUS:0,SCREEN_SPACE_RADIUS_SCALE:100,SCENE_CLIP_BOX:0},uniforms:{tNormal:{value:null},tDepth:{value:null},tNoise:{value:null},resolution:{value:new j},cameraNear:{value:null},cameraFar:{value:null},cameraProjectionMatrix:{value:new i},cameraProjectionMatrixInverse:{value:new i},cameraWorldMatrix:{value:new i},radius:{value:.25},distanceExponent:{value:1},thickness:{value:1},distanceFallOff:{value:1},scale:{value:1},sceneBoxMin:{value:new k(-1,-1,-1)},sceneBoxMax:{value:new k(1,1,1)}},vertexShader:`

		varying vec2 vUv;

		void main() {
			vUv = uv;
			gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 );
		}`,fragmentShader:`
		varying vec2 vUv;
		uniform highp sampler2D tNormal;
		uniform highp sampler2D tDepth;
		uniform sampler2D tNoise;
		uniform vec2 resolution;
		uniform float cameraNear;
		uniform float cameraFar;
		uniform mat4 cameraProjectionMatrix;
		uniform mat4 cameraProjectionMatrixInverse;
		uniform mat4 cameraWorldMatrix;
		uniform float radius;
		uniform float distanceExponent;
		uniform float thickness;
		uniform float distanceFallOff;
		uniform float scale;
		#if SCENE_CLIP_BOX == 1
			uniform vec3 sceneBoxMin;
			uniform vec3 sceneBoxMax;
		#endif

		#include <common>
		#include <packing>

		#ifndef FRAGMENT_OUTPUT
		#define FRAGMENT_OUTPUT vec4(vec3(ao), 1.)
		#endif

		vec3 getViewPosition( const in vec2 screenPosition, const in float depth ) {
			#ifdef USE_REVERSED_DEPTH_BUFFER
				vec4 clipSpacePosition = vec4( vec2( screenPosition ) * 2.0 - 1.0, depth, 1.0 );
			#else
				vec4 clipSpacePosition = vec4( vec3( screenPosition, depth ) * 2.0 - 1.0, 1.0 );
			#endif
			vec4 viewSpacePosition = cameraProjectionMatrixInverse * clipSpacePosition;
			return viewSpacePosition.xyz / viewSpacePosition.w;
		}

		float getDepth(const vec2 uv) {
			return textureLod(tDepth, uv.xy, 0.0).r;
		}

		float fetchDepth(const ivec2 uv) {
			return texelFetch(tDepth, uv.xy, 0).r;
		}

		float getViewZ(const in float depth) {
			#if PERSPECTIVE_CAMERA == 1
				return perspectiveDepthToViewZ(depth, cameraNear, cameraFar);
			#else
				return orthographicDepthToViewZ(depth, cameraNear, cameraFar);
			#endif
		}

		vec3 computeNormalFromDepth(const vec2 uv) {
			vec2 size = vec2(textureSize(tDepth, 0));
			ivec2 p = ivec2(uv * size);
			float c0 = fetchDepth(p);
			float l2 = fetchDepth(p - ivec2(2, 0));
			float l1 = fetchDepth(p - ivec2(1, 0));
			float r1 = fetchDepth(p + ivec2(1, 0));
			float r2 = fetchDepth(p + ivec2(2, 0));
			float b2 = fetchDepth(p - ivec2(0, 2));
			float b1 = fetchDepth(p - ivec2(0, 1));
			float t1 = fetchDepth(p + ivec2(0, 1));
			float t2 = fetchDepth(p + ivec2(0, 2));
			float dl = abs((2.0 * l1 - l2) - c0);
			float dr = abs((2.0 * r1 - r2) - c0);
			float db = abs((2.0 * b1 - b2) - c0);
			float dt = abs((2.0 * t1 - t2) - c0);
			vec3 ce = getViewPosition(uv, c0).xyz;
			vec3 dpdx = (dl < dr) ? ce - getViewPosition((uv - vec2(1.0 / size.x, 0.0)), l1).xyz : -ce + getViewPosition((uv + vec2(1.0 / size.x, 0.0)), r1).xyz;
			vec3 dpdy = (db < dt) ? ce - getViewPosition((uv - vec2(0.0, 1.0 / size.y)), b1).xyz : -ce + getViewPosition((uv + vec2(0.0, 1.0 / size.y)), t1).xyz;
			return normalize(cross(dpdx, dpdy));
		}

		vec3 getViewNormal(const vec2 uv) {
			#if NORMAL_VECTOR_TYPE == 2
				return normalize(textureLod(tNormal, uv, 0.).rgb);
			#elif NORMAL_VECTOR_TYPE == 1
				return unpackRGBToNormal(textureLod(tNormal, uv, 0.).rgb);
			#else
				return computeNormalFromDepth(uv);
			#endif
		}

		vec3 getSceneUvAndDepth(vec3 sampleViewPos) {
			vec4 sampleClipPos = cameraProjectionMatrix * vec4(sampleViewPos, 1.);
			vec2 sampleUv = sampleClipPos.xy / sampleClipPos.w * 0.5 + 0.5;
			float sampleSceneDepth = getDepth(sampleUv);
			return vec3(sampleUv, sampleSceneDepth);
		}

		void main() {
			float depth = getDepth(vUv.xy);

			#ifdef USE_REVERSED_DEPTH_BUFFER
				if (depth <= 0.0) {
					discard;
					return;
				}
			#else
				if (depth >= 1.0) {
					discard;
					return;
				}
			#endif
			
			vec3 viewPos = getViewPosition(vUv, depth);
			vec3 viewNormal = getViewNormal(vUv);

			float radiusToUse = radius;
			float distanceFalloffToUse = thickness;
			#if SCREEN_SPACE_RADIUS == 1
				float radiusScale = getViewPosition(vec2(0.5 + float(SCREEN_SPACE_RADIUS_SCALE) / resolution.x, 0.0), depth).x;
				radiusToUse *= radiusScale;
				distanceFalloffToUse *= radiusScale;
			#endif

			#if SCENE_CLIP_BOX == 1
				vec3 worldPos = (cameraWorldMatrix * vec4(viewPos, 1.0)).xyz;
				float boxDistance = length(max(vec3(0.0), max(sceneBoxMin - worldPos, worldPos - sceneBoxMax)));
				if (boxDistance > radiusToUse) {
					discard;
					return;
				}
			#endif

			vec2 noiseResolution = vec2(textureSize(tNoise, 0));
			vec2 noiseUv = vUv * resolution / noiseResolution;
			vec4 noiseTexel = textureLod(tNoise, noiseUv, 0.0);
			vec3 randomVec = noiseTexel.xyz * 2.0 - 1.0;
			vec3 tangent = normalize(vec3(randomVec.xy, 0.));
			vec3 bitangent = vec3(-tangent.y, tangent.x, 0.);
			mat3 kernelMatrix = mat3(tangent, bitangent, vec3(0., 0., 1.));

			const int DIRECTIONS = SAMPLES < 30 ? 3 : 5;
			const int STEPS = (SAMPLES + DIRECTIONS - 1) / DIRECTIONS;
			float ao = 0.0;
			for (int i = 0; i < DIRECTIONS; ++i) {

				float angle = float(i) / float(DIRECTIONS) * PI;
				vec4 sampleDir = vec4(cos(angle), sin(angle), 0., 0.5 + 0.5 * noiseTexel.w);
				sampleDir.xyz = normalize(kernelMatrix * sampleDir.xyz);

				#if PERSPECTIVE_CAMERA == 1
					vec3 viewDir = normalize(-viewPos.xyz);
				#else
					vec3 viewDir = vec3(0., 0., 1.);
				#endif
				vec3 sliceBitangent = normalize(cross(sampleDir.xyz, viewDir));
				vec3 sliceTangent = cross(sliceBitangent, viewDir);
				vec3 normalInSlice = normalize(viewNormal - sliceBitangent * dot(viewNormal, sliceBitangent));

				vec3 tangentToNormalInSlice = cross(normalInSlice, sliceBitangent);
				vec2 cosHorizons = vec2(dot(viewDir, tangentToNormalInSlice), dot(viewDir, -tangentToNormalInSlice));

				for (int j = 0; j < STEPS; ++j) {
					vec3 sampleViewOffset = sampleDir.xyz * radiusToUse * sampleDir.w * pow(float(j + 1) / float(STEPS), distanceExponent);

					vec3 sampleSceneUvDepth = getSceneUvAndDepth(viewPos + sampleViewOffset);
					vec3 sampleSceneViewPos = getViewPosition(sampleSceneUvDepth.xy, sampleSceneUvDepth.z);
					vec3 viewDelta = sampleSceneViewPos - viewPos;
					if (abs(viewDelta.z) < thickness) {
						float sampleCosHorizon = dot(viewDir, normalize(viewDelta));
						cosHorizons.x += max(0., (sampleCosHorizon - cosHorizons.x) * mix(1., 2. / float(j + 2), distanceFallOff));
					}

					sampleSceneUvDepth = getSceneUvAndDepth(viewPos - sampleViewOffset);
					sampleSceneViewPos = getViewPosition(sampleSceneUvDepth.xy, sampleSceneUvDepth.z);
					viewDelta = sampleSceneViewPos - viewPos;
					if (abs(viewDelta.z) < thickness) {
						float sampleCosHorizon = dot(viewDir, normalize(viewDelta));
						cosHorizons.y += max(0., (sampleCosHorizon - cosHorizons.y) * mix(1., 2. / float(j + 2), distanceFallOff));
					}
				}

				vec2 sinHorizons = sqrt(1. - cosHorizons * cosHorizons);
				float nx = dot(normalInSlice, sliceTangent);
				float ny = dot(normalInSlice, viewDir);
				float nxb = 1. / 2. * (acos(cosHorizons.y) - acos(cosHorizons.x) + sinHorizons.x * cosHorizons.x - sinHorizons.y * cosHorizons.y);
				float nyb = 1. / 2. * (2. - cosHorizons.x * cosHorizons.x - cosHorizons.y * cosHorizons.y);
				float occlusion = nx * nxb + ny * nyb;
				ao += occlusion;
			}

			ao = clamp(ao / float(DIRECTIONS), 0., 1.);
		#if SCENE_CLIP_BOX == 1
			ao = mix(ao, 1., smoothstep(0., radiusToUse, boxDistance));
		#endif
			ao = pow(ao, scale);

			gl_FragColor = FRAGMENT_OUTPUT;
		}`},Lt={name:`GTAODepthShader`,defines:{PERSPECTIVE_CAMERA:1},uniforms:{tDepth:{value:null},cameraNear:{value:null},cameraFar:{value:null}},vertexShader:`
		varying vec2 vUv;

		void main() {
			vUv = uv;
			gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 );
		}`,fragmentShader:`
		uniform sampler2D tDepth;
		uniform float cameraNear;
		uniform float cameraFar;
		varying vec2 vUv;

		#include <packing>

		float getLinearDepth( const in vec2 screenPosition ) {
			#if PERSPECTIVE_CAMERA == 1
				float fragCoordZ = texture2D( tDepth, screenPosition ).x;
				float viewZ = perspectiveDepthToViewZ( fragCoordZ, cameraNear, cameraFar );
				return viewZToOrthographicDepth( viewZ, cameraNear, cameraFar );
			#else
				return texture2D( tDepth, screenPosition ).x;
			#endif
		}

		void main() {
			float depth = getLinearDepth( vUv );
			gl_FragColor = vec4( vec3( 1.0 - depth ), 1.0 );

		}`},Rt={name:`GTAOBlendShader`,uniforms:{tDiffuse:{value:null},intensity:{value:1}},vertexShader:`
		varying vec2 vUv;

		void main() {
			vUv = uv;
			gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 );
		}`,fragmentShader:`
		uniform float intensity;
		uniform sampler2D tDiffuse;
		varying vec2 vUv;

		void main() {
			vec4 texel = texture2D( tDiffuse, vUv );
			gl_FragColor = vec4(mix(vec3(1.), texel.rgb, intensity), texel.a);
		}`};function zt(e=5){let t=Math.floor(e)%2==0?Math.floor(e)+1:Math.floor(e),n=Bt(t),r=n.length,i=new Uint8Array(r*4);for(let e=0;e<r;++e){let t=n[e],a=2*Math.PI*t/r,o=new k(Math.cos(a),Math.sin(a),0).normalize();i[e*4]=(o.x*.5+.5)*255,i[e*4+1]=(o.y*.5+.5)*255,i[e*4+2]=127,i[e*4+3]=255}let a=new A(i,t,t);return a.wrapS=T,a.wrapT=T,a.needsUpdate=!0,a}function Bt(e){let t=Math.floor(e)%2==0?Math.floor(e)+1:Math.floor(e),n=t*t,r=Array(n).fill(0),i=Math.floor(t/2),a=t-1;for(let e=1;e<=n;)i===-1&&a===t?(a=t-2,i=0):(a===t&&(a=0),i<0&&(i=t-1)),r[i*t+a]===0?(r[i*t+a]=e++,a++,i--):(a-=2,i++);return r}var Vt={name:`PoissonDenoiseShader`,defines:{SAMPLES:16,SAMPLE_VECTORS:Ht(16,2,1),NORMAL_VECTOR_TYPE:1},uniforms:{tDiffuse:{value:null},tNormal:{value:null},tDepth:{value:null},tNoise:{value:null},resolution:{value:new j},cameraProjectionMatrixInverse:{value:new i},lumaPhi:{value:5},depthPhi:{value:5},normalPhi:{value:5},radius:{value:4},index:{value:0}},vertexShader:`

		varying vec2 vUv;

		void main() {
			vUv = uv;
			gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 );
		}`,fragmentShader:`

		varying vec2 vUv;

		uniform sampler2D tDiffuse;
		uniform sampler2D tNormal;
		uniform sampler2D tDepth;
		uniform sampler2D tNoise;
		uniform vec2 resolution;
		uniform mat4 cameraProjectionMatrixInverse;
		uniform float lumaPhi;
		uniform float depthPhi;
		uniform float normalPhi;
		uniform float radius;
		uniform int index;

		#include <common>
		#include <packing>

		#ifndef SAMPLE_LUMINANCE
		#define SAMPLE_LUMINANCE dot(vec3(0.2125, 0.7154, 0.0721), a)
		#endif

		#ifndef FRAGMENT_OUTPUT
		#define FRAGMENT_OUTPUT vec4(denoised, 1.)
		#endif

		float getLuminance(const in vec3 a) {
			return SAMPLE_LUMINANCE;
		}

		const vec3 poissonDisk[SAMPLES] = SAMPLE_VECTORS;

		vec3 getViewPosition( const in vec2 screenPosition, const in float depth ) {
			#ifdef USE_REVERSED_DEPTH_BUFFER
				vec4 clipSpacePosition = vec4( vec2( screenPosition ) * 2.0 - 1.0, depth, 1.0 );
			#else
				vec4 clipSpacePosition = vec4( vec3( screenPosition, depth ) * 2.0 - 1.0, 1.0 );
			#endif
			vec4 viewSpacePosition = cameraProjectionMatrixInverse * clipSpacePosition;
			return viewSpacePosition.xyz / viewSpacePosition.w;
		}

		float getDepth(const vec2 uv) {
			return textureLod(tDepth, uv.xy, 0.0).r;
		}

		float fetchDepth(const ivec2 uv) {
			return texelFetch(tDepth, uv.xy, 0).r;
		}

		vec3 computeNormalFromDepth(const vec2 uv) {
			vec2 size = vec2(textureSize(tDepth, 0));
			ivec2 p = ivec2(uv * size);
			float c0 = fetchDepth(p);
			float l2 = fetchDepth(p - ivec2(2, 0));
			float l1 = fetchDepth(p - ivec2(1, 0));
			float r1 = fetchDepth(p + ivec2(1, 0));
			float r2 = fetchDepth(p + ivec2(2, 0));
			float b2 = fetchDepth(p - ivec2(0, 2));
			float b1 = fetchDepth(p - ivec2(0, 1));
			float t1 = fetchDepth(p + ivec2(0, 1));
			float t2 = fetchDepth(p + ivec2(0, 2));
			float dl = abs((2.0 * l1 - l2) - c0);
			float dr = abs((2.0 * r1 - r2) - c0);
			float db = abs((2.0 * b1 - b2) - c0);
			float dt = abs((2.0 * t1 - t2) - c0);
			vec3 ce = getViewPosition(uv, c0).xyz;
			vec3 dpdx = (dl < dr) ?  ce - getViewPosition((uv - vec2(1.0 / size.x, 0.0)), l1).xyz
									: -ce + getViewPosition((uv + vec2(1.0 / size.x, 0.0)), r1).xyz;
			vec3 dpdy = (db < dt) ?  ce - getViewPosition((uv - vec2(0.0, 1.0 / size.y)), b1).xyz
									: -ce + getViewPosition((uv + vec2(0.0, 1.0 / size.y)), t1).xyz;
			return normalize(cross(dpdx, dpdy));
		}

		vec3 getViewNormal(const vec2 uv) {
		#if NORMAL_VECTOR_TYPE == 2
			return normalize(textureLod(tNormal, uv, 0.).rgb);
		#elif NORMAL_VECTOR_TYPE == 1
			return unpackRGBToNormal(textureLod(tNormal, uv, 0.).rgb);
		#else
			return computeNormalFromDepth(uv);
		#endif
		}

		void denoiseSample(in vec3 center, in vec3 viewNormal, in vec3 viewPos, in vec2 sampleUv, inout vec3 denoised, inout float totalWeight) {
			vec4 sampleTexel = textureLod(tDiffuse, sampleUv, 0.0);
			float sampleDepth = getDepth(sampleUv);
			vec3 sampleNormal = getViewNormal(sampleUv);
			vec3 neighborColor = sampleTexel.rgb;
			vec3 viewPosSample = getViewPosition(sampleUv, sampleDepth);

			float normalDiff = dot(viewNormal, sampleNormal);
			float normalSimilarity = pow(max(normalDiff, 0.), normalPhi);
			float lumaDiff = abs(getLuminance(neighborColor) - getLuminance(center));
			float lumaSimilarity = max(1.0 - lumaDiff / lumaPhi, 0.0);
			float depthDiff = abs(dot(viewPos - viewPosSample, viewNormal));
			float depthSimilarity = max(1. - depthDiff / depthPhi, 0.);
			float w = lumaSimilarity * depthSimilarity * normalSimilarity;

			denoised += w * neighborColor;
			totalWeight += w;
		}

		void main() {
			float depth = getDepth(vUv.xy);
			vec3 viewNormal = getViewNormal(vUv);
			if (depth == 1. || dot(viewNormal, viewNormal) == 0.) {
				discard;
				return;
			}
			vec4 texel = textureLod(tDiffuse, vUv, 0.0);
			vec3 center = texel.rgb;
			vec3 viewPos = getViewPosition(vUv, depth);

			vec2 noiseResolution = vec2(textureSize(tNoise, 0));
			vec2 noiseUv = vUv * resolution / noiseResolution;
			vec4 noiseTexel = textureLod(tNoise, noiseUv, 0.0);
      		vec2 noiseVec = vec2(sin(noiseTexel[index % 4] * 2. * PI), cos(noiseTexel[index % 4] * 2. * PI));
    		mat2 rotationMatrix = mat2(noiseVec.x, -noiseVec.y, noiseVec.x, noiseVec.y);

			float totalWeight = 1.0;
			vec3 denoised = texel.rgb;
			for (int i = 0; i < SAMPLES; i++) {
				vec3 sampleDir = poissonDisk[i];
				vec2 offset = rotationMatrix * (sampleDir.xy * (1. + sampleDir.z * (radius - 1.)) / resolution);
				vec2 sampleUv = vUv + offset;
				denoiseSample(center, viewNormal, viewPos, sampleUv, denoised, totalWeight);
			}

			if (totalWeight > 0.) {
				denoised /= totalWeight;
			}
			gl_FragColor = FRAGMENT_OUTPUT;
		}`};function Ht(e,t,n){let r=Ut(e,t,n),i=`vec3[SAMPLES](`;for(let t=0;t<e;t++){let n=r[t];i+=`vec3(${n.x}, ${n.y}, ${n.z})${t<e-1?`,`:`)`}`}return i}function Ut(e,t,n){let r=[];for(let i=0;i<e;i++){let a=2*Math.PI*t*i/e,o=(i/(e-1))**n;r.push(new k(Math.cos(a),Math.sin(a),o))}return r}var Wt={name:`CopyShader`,uniforms:{tDiffuse:{value:null},opacity:{value:1}},vertexShader:`

		varying vec2 vUv;

		void main() {

			vUv = uv;
			gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 );

		}`,fragmentShader:`

		uniform float opacity;

		uniform sampler2D tDiffuse;

		varying vec2 vUv;

		void main() {

			vec4 texel = texture2D( tDiffuse, vUv );
			gl_FragColor = opacity * texel;


		}`},Gt=class{constructor(e=Math){this.grad3=[[1,1,0],[-1,1,0],[1,-1,0],[-1,-1,0],[1,0,1],[-1,0,1],[1,0,-1],[-1,0,-1],[0,1,1],[0,-1,1],[0,1,-1],[0,-1,-1]],this.grad4=[[0,1,1,1],[0,1,1,-1],[0,1,-1,1],[0,1,-1,-1],[0,-1,1,1],[0,-1,1,-1],[0,-1,-1,1],[0,-1,-1,-1],[1,0,1,1],[1,0,1,-1],[1,0,-1,1],[1,0,-1,-1],[-1,0,1,1],[-1,0,1,-1],[-1,0,-1,1],[-1,0,-1,-1],[1,1,0,1],[1,1,0,-1],[1,-1,0,1],[1,-1,0,-1],[-1,1,0,1],[-1,1,0,-1],[-1,-1,0,1],[-1,-1,0,-1],[1,1,1,0],[1,1,-1,0],[1,-1,1,0],[1,-1,-1,0],[-1,1,1,0],[-1,1,-1,0],[-1,-1,1,0],[-1,-1,-1,0]],this.p=[];for(let t=0;t<256;t++)this.p[t]=Math.floor(e.random()*256);this.perm=[];for(let e=0;e<512;e++)this.perm[e]=this.p[e&255];this.simplex=[[0,1,2,3],[0,1,3,2],[0,0,0,0],[0,2,3,1],[0,0,0,0],[0,0,0,0],[0,0,0,0],[1,2,3,0],[0,2,1,3],[0,0,0,0],[0,3,1,2],[0,3,2,1],[0,0,0,0],[0,0,0,0],[0,0,0,0],[1,3,2,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[1,2,0,3],[0,0,0,0],[1,3,0,2],[0,0,0,0],[0,0,0,0],[0,0,0,0],[2,3,0,1],[2,3,1,0],[1,0,2,3],[1,0,3,2],[0,0,0,0],[0,0,0,0],[0,0,0,0],[2,0,3,1],[0,0,0,0],[2,1,3,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[0,0,0,0],[2,0,1,3],[0,0,0,0],[0,0,0,0],[0,0,0,0],[3,0,1,2],[3,0,2,1],[0,0,0,0],[3,1,2,0],[2,1,0,3],[0,0,0,0],[0,0,0,0],[0,0,0,0],[3,1,0,2],[0,0,0,0],[3,2,0,1],[3,2,1,0]]}noise(e,t){let n,r,i,a=.5*(Math.sqrt(3)-1),o=(e+t)*a,s=Math.floor(e+o),c=Math.floor(t+o),l=(3-Math.sqrt(3))/6,u=(s+c)*l,d=s-u,f=c-u,p=e-d,m=t-f,h,g;p>m?(h=1,g=0):(h=0,g=1);let _=p-h+l,v=m-g+l,y=p-1+2*l,b=m-1+2*l,x=s&255,S=c&255,C=this.perm[x+this.perm[S]]%12,w=this.perm[x+h+this.perm[S+g]]%12,T=this.perm[x+1+this.perm[S+1]]%12,E=.5-p*p-m*m;E<0?n=0:(E*=E,n=E*E*this._dot(this.grad3[C],p,m));let D=.5-_*_-v*v;D<0?r=0:(D*=D,r=D*D*this._dot(this.grad3[w],_,v));let O=.5-y*y-b*b;return O<0?i=0:(O*=O,i=O*O*this._dot(this.grad3[T],y,b)),70*(n+r+i)}noise3d(e,t,n){let r,i,a,o,s=(e+t+n)*(1/3),c=Math.floor(e+s),l=Math.floor(t+s),u=Math.floor(n+s),d=1/6,f=(c+l+u)*d,p=c-f,m=l-f,h=u-f,g=e-p,_=t-m,v=n-h,y,b,x,S,C,w;g>=_?_>=v?(y=1,b=0,x=0,S=1,C=1,w=0):g>=v?(y=1,b=0,x=0,S=1,C=0,w=1):(y=0,b=0,x=1,S=1,C=0,w=1):_<v?(y=0,b=0,x=1,S=0,C=1,w=1):g<v?(y=0,b=1,x=0,S=0,C=1,w=1):(y=0,b=1,x=0,S=1,C=1,w=0);let T=g-y+d,E=_-b+d,D=v-x+d,O=g-S+2*d,k=_-C+2*d,ee=v-w+2*d,A=g-1+3*d,j=_-1+3*d,M=v-1+3*d,N=c&255,P=l&255,F=u&255,te=this.perm[N+this.perm[P+this.perm[F]]]%12,ne=this.perm[N+y+this.perm[P+b+this.perm[F+x]]]%12,I=this.perm[N+S+this.perm[P+C+this.perm[F+w]]]%12,re=this.perm[N+1+this.perm[P+1+this.perm[F+1]]]%12,L=.6-g*g-_*_-v*v;L<0?r=0:(L*=L,r=L*L*this._dot3(this.grad3[te],g,_,v));let R=.6-T*T-E*E-D*D;R<0?i=0:(R*=R,i=R*R*this._dot3(this.grad3[ne],T,E,D));let z=.6-O*O-k*k-ee*ee;z<0?a=0:(z*=z,a=z*z*this._dot3(this.grad3[I],O,k,ee));let B=.6-A*A-j*j-M*M;return B<0?o=0:(B*=B,o=B*B*this._dot3(this.grad3[re],A,j,M)),32*(r+i+a+o)}noise4d(e,t,n,r){let i=this.grad4,a=this.simplex,o=this.perm,s=(Math.sqrt(5)-1)/4,c=(5-Math.sqrt(5))/20,l,u,d,f,p,m=(e+t+n+r)*s,h=Math.floor(e+m),g=Math.floor(t+m),_=Math.floor(n+m),v=Math.floor(r+m),y=(h+g+_+v)*c,b=h-y,x=g-y,S=_-y,C=v-y,w=e-b,T=t-x,E=n-S,D=r-C,O=w>T?32:0,k=w>E?16:0,ee=T>E?8:0,A=w>D?4:0,j=T>D?2:0,M=+(E>D),N=O+k+ee+A+j+M,P=+(a[N][0]>=3),F=+(a[N][1]>=3),te=+(a[N][2]>=3),ne=+(a[N][3]>=3),I=+(a[N][0]>=2),re=+(a[N][1]>=2),L=+(a[N][2]>=2),R=+(a[N][3]>=2),z=+(a[N][0]>=1),B=+(a[N][1]>=1),ie=+(a[N][2]>=1),V=+(a[N][3]>=1),ae=w-P+c,H=T-F+c,oe=E-te+c,se=D-ne+c,ce=w-I+2*c,le=T-re+2*c,ue=E-L+2*c,de=D-R+2*c,fe=w-z+3*c,pe=T-B+3*c,me=E-ie+3*c,he=D-V+3*c,ge=w-1+4*c,_e=T-1+4*c,ve=E-1+4*c,ye=D-1+4*c,U=h&255,W=g&255,G=_&255,K=v&255,be=o[U+o[W+o[G+o[K]]]]%32,xe=o[U+P+o[W+F+o[G+te+o[K+ne]]]]%32,Se=o[U+I+o[W+re+o[G+L+o[K+R]]]]%32,Ce=o[U+z+o[W+B+o[G+ie+o[K+V]]]]%32,we=o[U+1+o[W+1+o[G+1+o[K+1]]]]%32,q=.6-w*w-T*T-E*E-D*D;q<0?l=0:(q*=q,l=q*q*this._dot4(i[be],w,T,E,D));let J=.6-ae*ae-H*H-oe*oe-se*se;J<0?u=0:(J*=J,u=J*J*this._dot4(i[xe],ae,H,oe,se));let Te=.6-ce*ce-le*le-ue*ue-de*de;Te<0?d=0:(Te*=Te,d=Te*Te*this._dot4(i[Se],ce,le,ue,de));let Ee=.6-fe*fe-pe*pe-me*me-he*he;Ee<0?f=0:(Ee*=Ee,f=Ee*Ee*this._dot4(i[Ce],fe,pe,me,he));let De=.6-ge*ge-_e*_e-ve*ve-ye*ye;return De<0?p=0:(De*=De,p=De*De*this._dot4(i[we],ge,_e,ve,ye)),27*(l+u+d+f+p)}_dot(e,t,n){return e[0]*t+e[1]*n}_dot3(e,t,n,r){return e[0]*t+e[1]*n+e[2]*r}_dot4(e,t,n,r,i){return e[0]*t+e[1]*n+e[2]*r+e[3]*i}},Kt=class e extends Mt{constructor(e,t,n=512,i=512,a,o,s){super(),this.width=n,this.height=i,this.clear=!0,this.camera=t,this.scene=e,this.output=0,this._renderGBuffer=!0,this._visibilityCache=[],this.blendIntensity=1,this.pdRings=2,this.pdRadiusExponent=2,this.pdSamples=16,this.gtaoNoiseTexture=zt(),this.pdNoiseTexture=this._generateNoise(),this.gtaoRenderTarget=new y(this.width,this.height,{type:p,depthBuffer:!1}),this.pdRenderTarget=this.gtaoRenderTarget.clone(),this.gtaoMaterial=new I({defines:Object.assign({},It.defines),uniforms:w.clone(It.uniforms),vertexShader:It.vertexShader,fragmentShader:It.fragmentShader,blending:0,depthTest:!1,depthWrite:!1}),this.gtaoMaterial.defines.PERSPECTIVE_CAMERA=+!!this.camera.isPerspectiveCamera,this.gtaoMaterial.uniforms.tNoise.value=this.gtaoNoiseTexture,this.gtaoMaterial.uniforms.resolution.value.set(this.width,this.height),this.gtaoMaterial.uniforms.cameraNear.value=this.camera.near,this.gtaoMaterial.uniforms.cameraFar.value=this.camera.far,this.normalMaterial=new r,this.normalMaterial.blending=0,this.pdMaterial=new I({defines:Object.assign({},Vt.defines),uniforms:w.clone(Vt.uniforms),vertexShader:Vt.vertexShader,fragmentShader:Vt.fragmentShader,depthTest:!1,depthWrite:!1}),this.pdMaterial.uniforms.tDiffuse.value=this.gtaoRenderTarget.texture,this.pdMaterial.uniforms.tNoise.value=this.pdNoiseTexture,this.pdMaterial.uniforms.resolution.value.set(this.width,this.height),this.pdMaterial.uniforms.lumaPhi.value=10,this.pdMaterial.uniforms.depthPhi.value=2,this.pdMaterial.uniforms.normalPhi.value=3,this.pdMaterial.uniforms.radius.value=8,this.depthRenderMaterial=new I({defines:Object.assign({},Lt.defines),uniforms:w.clone(Lt.uniforms),vertexShader:Lt.vertexShader,fragmentShader:Lt.fragmentShader,blending:0}),this.depthRenderMaterial.uniforms.cameraNear.value=this.camera.near,this.depthRenderMaterial.uniforms.cameraFar.value=this.camera.far,this.copyMaterial=new I({uniforms:w.clone(Wt.uniforms),vertexShader:Wt.vertexShader,fragmentShader:Wt.fragmentShader,transparent:!0,depthTest:!1,depthWrite:!1,blendSrc:208,blendDst:200,blendEquation:100,blendSrcAlpha:206,blendDstAlpha:200,blendEquationAlpha:100}),this.blendMaterial=new I({uniforms:w.clone(Rt.uniforms),vertexShader:Rt.vertexShader,fragmentShader:Rt.fragmentShader,transparent:!0,depthTest:!1,depthWrite:!1,blending:5,blendSrc:208,blendDst:200,blendEquation:100,blendSrcAlpha:206,blendDstAlpha:200,blendEquationAlpha:100}),this._fsQuad=new Ft(null),this._originalClearColor=new C,this.setGBuffer(a?a.depthTexture:void 0,a?a.normalTexture:void 0),o!==void 0&&this.updateGtaoMaterial(o),s!==void 0&&this.updatePdMaterial(s)}setSize(e,t){this.width=e,this.height=t,this.gtaoRenderTarget.setSize(e,t),this.normalRenderTarget&&this.normalRenderTarget.setSize(e,t),this.pdRenderTarget.setSize(e,t),this.gtaoMaterial.uniforms.resolution.value.set(e,t),this.gtaoMaterial.uniforms.cameraProjectionMatrix.value.copy(this.camera.projectionMatrix),this.gtaoMaterial.uniforms.cameraProjectionMatrixInverse.value.copy(this.camera.projectionMatrixInverse),this.pdMaterial.uniforms.resolution.value.set(e,t),this.pdMaterial.uniforms.cameraProjectionMatrixInverse.value.copy(this.camera.projectionMatrixInverse)}dispose(){this.gtaoNoiseTexture.dispose(),this.pdNoiseTexture.dispose(),this.normalRenderTarget&&this.normalRenderTarget.dispose(),this.gtaoRenderTarget.dispose(),this.pdRenderTarget.dispose(),this.normalMaterial.dispose(),this.pdMaterial.dispose(),this.copyMaterial.dispose(),this.depthRenderMaterial.dispose(),this._fsQuad.dispose()}get gtaoMap(){return this.pdRenderTarget.texture}setGBuffer(e,t){if(e!==void 0)this.depthTexture=e,this.normalTexture=t,this._renderGBuffer=!1;else{if(this.normalRenderTarget===void 0){let e=new D;e.format=O,e.type=te,this.normalRenderTarget=new y(this.width,this.height,{minFilter:g,magFilter:g,type:p,depthTexture:e})}this.depthTexture=this.normalRenderTarget.depthTexture,this.normalTexture=this.normalRenderTarget.texture,this._renderGBuffer=!0}let n=+!!this.normalTexture;this.gtaoMaterial.defines.NORMAL_VECTOR_TYPE=n,this.gtaoMaterial.needsUpdate=!0,this.gtaoMaterial.uniforms.tNormal.value=this.normalTexture,this.gtaoMaterial.uniforms.tDepth.value=this.depthTexture,this.pdMaterial.defines.NORMAL_VECTOR_TYPE=n,this.pdMaterial.needsUpdate=!0,this.pdMaterial.uniforms.tNormal.value=this.normalTexture,this.pdMaterial.uniforms.tDepth.value=this.depthTexture,this.depthRenderMaterial.uniforms.tDepth.value=this.depthTexture}setSceneClipBox(e){e?(this.gtaoMaterial.needsUpdate=this.gtaoMaterial.defines.SCENE_CLIP_BOX!==1,this.gtaoMaterial.defines.SCENE_CLIP_BOX=1,this.gtaoMaterial.uniforms.sceneBoxMin.value.copy(e.min),this.gtaoMaterial.uniforms.sceneBoxMax.value.copy(e.max)):(this.gtaoMaterial.needsUpdate=this.gtaoMaterial.defines.SCENE_CLIP_BOX===0,this.gtaoMaterial.defines.SCENE_CLIP_BOX=0)}updateGtaoMaterial(e){e.radius!==void 0&&(this.gtaoMaterial.uniforms.radius.value=e.radius),e.distanceExponent!==void 0&&(this.gtaoMaterial.uniforms.distanceExponent.value=e.distanceExponent),e.thickness!==void 0&&(this.gtaoMaterial.uniforms.thickness.value=e.thickness),e.distanceFallOff!==void 0&&(this.gtaoMaterial.uniforms.distanceFallOff.value=e.distanceFallOff,this.gtaoMaterial.needsUpdate=!0),e.scale!==void 0&&(this.gtaoMaterial.uniforms.scale.value=e.scale),e.samples!==void 0&&e.samples!==this.gtaoMaterial.defines.SAMPLES&&(this.gtaoMaterial.defines.SAMPLES=e.samples,this.gtaoMaterial.needsUpdate=!0),e.screenSpaceRadius!==void 0&&+!!e.screenSpaceRadius!==this.gtaoMaterial.defines.SCREEN_SPACE_RADIUS&&(this.gtaoMaterial.defines.SCREEN_SPACE_RADIUS=+!!e.screenSpaceRadius,this.gtaoMaterial.needsUpdate=!0)}updatePdMaterial(e){let t=!1;e.lumaPhi!==void 0&&(this.pdMaterial.uniforms.lumaPhi.value=e.lumaPhi),e.depthPhi!==void 0&&(this.pdMaterial.uniforms.depthPhi.value=e.depthPhi),e.normalPhi!==void 0&&(this.pdMaterial.uniforms.normalPhi.value=e.normalPhi),e.radius!==void 0&&e.radius!==this.radius&&(this.pdMaterial.uniforms.radius.value=e.radius),e.radiusExponent!==void 0&&e.radiusExponent!==this.pdRadiusExponent&&(this.pdRadiusExponent=e.radiusExponent,t=!0),e.rings!==void 0&&e.rings!==this.pdRings&&(this.pdRings=e.rings,t=!0),e.samples!==void 0&&e.samples!==this.pdSamples&&(this.pdSamples=e.samples,t=!0),t&&(this.pdMaterial.defines.SAMPLES=this.pdSamples,this.pdMaterial.defines.SAMPLE_VECTORS=Ht(this.pdSamples,this.pdRings,this.pdRadiusExponent),this.pdMaterial.needsUpdate=!0)}render(t,n,r){switch(this._renderGBuffer&&(this._overrideVisibility(),this._renderOverride(t,this.normalMaterial,this.normalRenderTarget,7829503,1),this._restoreVisibility()),this.gtaoMaterial.uniforms.cameraNear.value=this.camera.near,this.gtaoMaterial.uniforms.cameraFar.value=this.camera.far,this.gtaoMaterial.uniforms.cameraProjectionMatrix.value.copy(this.camera.projectionMatrix),this.gtaoMaterial.uniforms.cameraProjectionMatrixInverse.value.copy(this.camera.projectionMatrixInverse),this.gtaoMaterial.uniforms.cameraWorldMatrix.value.copy(this.camera.matrixWorld),this._renderPass(t,this.gtaoMaterial,this.gtaoRenderTarget,16777215,1),this.pdMaterial.uniforms.cameraProjectionMatrixInverse.value.copy(this.camera.projectionMatrixInverse),this._renderPass(t,this.pdMaterial,this.pdRenderTarget,16777215,1),this.output){case e.OUTPUT.Off:break;case e.OUTPUT.Diffuse:this.copyMaterial.uniforms.tDiffuse.value=r.texture,this.copyMaterial.blending=0,this._renderPass(t,this.copyMaterial,this.renderToScreen?null:n);break;case e.OUTPUT.AO:this.copyMaterial.uniforms.tDiffuse.value=this.gtaoRenderTarget.texture,this.copyMaterial.blending=0,this._renderPass(t,this.copyMaterial,this.renderToScreen?null:n);break;case e.OUTPUT.Denoise:this.copyMaterial.uniforms.tDiffuse.value=this.pdRenderTarget.texture,this.copyMaterial.blending=0,this._renderPass(t,this.copyMaterial,this.renderToScreen?null:n);break;case e.OUTPUT.Depth:this.depthRenderMaterial.uniforms.cameraNear.value=this.camera.near,this.depthRenderMaterial.uniforms.cameraFar.value=this.camera.far,this._renderPass(t,this.depthRenderMaterial,this.renderToScreen?null:n);break;case e.OUTPUT.Normal:this.copyMaterial.uniforms.tDiffuse.value=this.normalTexture||null,this.copyMaterial.blending=0,this._renderPass(t,this.copyMaterial,this.renderToScreen?null:n);break;case e.OUTPUT.Default:this.copyMaterial.uniforms.tDiffuse.value=r.texture,this.copyMaterial.blending=0,this._renderPass(t,this.copyMaterial,this.renderToScreen?null:n),this.blendMaterial.uniforms.intensity.value=this.blendIntensity,this.blendMaterial.uniforms.tDiffuse.value=this.pdRenderTarget.texture,this._renderPass(t,this.blendMaterial,this.renderToScreen?null:n);break;default:console.warn(`THREE.GTAOPass: Unknown output type.`)}}_renderPass(e,t,n,r,i){e.getClearColor(this._originalClearColor);let a=e.getClearAlpha(),o=e.autoClear;e.setRenderTarget(n),e.autoClear=!1,r!=null&&(e.setClearColor(r),e.setClearAlpha(i||0),e.clear()),this._fsQuad.material=t,this._fsQuad.render(e),e.autoClear=o,e.setClearColor(this._originalClearColor),e.setClearAlpha(a)}_renderOverride(e,t,n,r,i){e.getClearColor(this._originalClearColor);let a=e.getClearAlpha(),o=e.autoClear;e.setRenderTarget(n),e.autoClear=!1,r=t.clearColor||r,i=t.clearAlpha||i,r!=null&&(e.setClearColor(r),e.setClearAlpha(i||0),e.clear()),this.scene.overrideMaterial=t,e.render(this.scene,this.camera),this.scene.overrideMaterial=null,e.autoClear=o,e.setClearColor(this._originalClearColor),e.setClearAlpha(a)}_overrideVisibility(){let e=this.scene,t=this._visibilityCache;e.traverse(function(e){(e.isPoints||e.isLine||e.isLine2)&&e.visible&&(e.visible=!1,t.push(e))})}_restoreVisibility(){let e=this._visibilityCache;for(let t=0;t<e.length;t++)e[t].visible=!0;e.length=0}_generateNoise(e=64){let t=new Gt,n=e*e*4,r=new Uint8Array(n);for(let n=0;n<e;n++)for(let i=0;i<e;i++){let a=n,o=i;r[(n*e+i)*4]=(t.noise(a,o)*.5+.5)*255,r[(n*e+i)*4+1]=(t.noise(a+e,o)*.5+.5)*255,r[(n*e+i)*4+2]=(t.noise(a,o+e)*.5+.5)*255,r[(n*e+i)*4+3]=(t.noise(a+e,o+e)*.5+.5)*255}let i=new A(r,e,e,v,E);return i.wrapS=T,i.wrapT=T,i.needsUpdate=!0,i}};Kt.OUTPUT={Off:-1,Default:0,Diffuse:1,Depth:2,Normal:3,AO:4,Denoise:5};var qt=`
  varying vec2 vUv;

  void main() {
    vUv = uv;
    gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
  }
`,Jt=`
  #include <packing>

  uniform sampler2D tDiffuse; // scena desenată
  uniform sampler2D tNormal; // normalele a ce e opac (în sistemul camerei); în a, tăria conturului
  uniform sampler2D tDepth; // adâncimea lor
  uniform vec2 pixel; // distanța până la vecin (un pixel, doi pe ecranele dense), în coordonate de textură
  uniform float cameraNear;
  uniform float cameraFar;
  uniform vec3 color;
  uniform float strength;

  varying vec2 vUv;

  float distanceAt(vec2 uv) {
    return -perspectiveDepthToViewZ(texture2D(tDepth, uv).x, cameraNear, cameraFar);
  }

  vec3 normalAt(vec2 uv) {
    return texture2D(tNormal, uv).xyz * 2.0 - 1.0;
  }

  // Pe o axă: marginea obiectului (vecinii, împreună, sunt mult mai departe decât arată suprafața:
  // linia stă pe obiect, nu pe ce e în spatele lui) și muchia (vecinul de după e pe aceeași
  // suprafață, dar pe o față cu altă orientare).
  float edgeAlong(vec2 axis, float z, vec3 n) {
    float before = distanceAt(vUv - axis);
    float after = distanceAt(vUv + axis);
    float outline = smoothstep(0.01, 0.03, (before + after - 2.0 * z) / z);
    float sameSurface = 1.0 - step(0.01, abs(after - z) / z);
    float crease = sameSurface * smoothstep(0.03, 0.12, 1.0 - dot(n, normalAt(vUv + axis)));
    return max(outline, crease);
  }

  void main() {
    vec4 scene = texture2D(tDiffuse, vUv);
    float z = distanceAt(vUv);
    vec3 n = normalAt(vUv);
    float edge = max(edgeAlong(vec2(pixel.x, 0.0), z, n), edgeAlong(vec2(0.0, pixel.y), z, n));
    edge *= strength * texture2D(tNormal, vUv).a;
    gl_FragColor = vec4(mix(scene.rgb, color, edge), scene.a);
  }
`,Yt=new C;function Xt(e,t,n,r,i){let a=[];t.traverseVisible(e=>{if(!(e.isMesh||e.isLine||e.isPoints))return;let t=[e.material].flat();t.every(e=>e.visible)&&(!e.isMesh||e.userData.edges===!1||t.some(e=>e.transparent||!e.depthWrite)?(e.visible=!1,a.push([e,null])):(a.push([e,e.material]),e.material=i(t[0].userData.edges??1)))});let o=t.background,s=e.shadowMap.autoUpdate,c=e.getClearAlpha();e.getClearColor(Yt),t.background=null,e.shadowMap.autoUpdate=!1,e.setClearColor(8421631,1),e.setRenderTarget(r),e.render(t,n),e.setClearColor(Yt,c),e.shadowMap.autoUpdate=s,t.background=o;for(let[e,t]of a)t?e.material=t:e.visible=!0}var Zt=class extends Mt{constructor(e,t,{color:n,strength:r=1}){super(),this.scene=e,this.camera=t,this.normals=new y(1,1,{minFilter:g,magFilter:g,depthTexture:new D(1,1)}),this.normalMaterials=new Map,this.material=new I({uniforms:{tDiffuse:{value:null},tNormal:{value:this.normals.texture},tDepth:{value:this.normals.depthTexture},pixel:{value:new j},cameraNear:{value:.1},cameraFar:{value:1e3},color:{value:new C(n)},strength:{value:r}},vertexShader:qt,fragmentShader:Jt,depthTest:!1,depthWrite:!1}),this.quad=new Ft(this.material)}normalsFor(e){let t=this.normalMaterials.get(e);return t||(t=new r({side:2,opacity:e,blending:0}),this.normalMaterials.set(e,t)),t}setSize(e,t){this.normals.setSize(e,t)}render(e,t,n){Xt(e,this.scene,this.camera,this.normals,e=>this.normalsFor(e));let r=this.material.uniforms,i=Math.max(1,Math.round(e.getPixelRatio()));r.pixel.value.set(i/this.normals.width,i/this.normals.height),r.tDiffuse.value=n.texture,r.cameraNear.value=this.camera.near,r.cameraFar.value=this.camera.far,e.setRenderTarget(this.renderToScreen?null:t),this.quad.render(e)}dispose(){this.normals.depthTexture.dispose(),this.normals.dispose();for(let e of this.normalMaterials.values())e.dispose();this.material.dispose(),this.quad.dispose()}},Qt=class extends Kt{needsDepthTexture=!0;setDepthTexture(e){this.setGBuffer(e)}};function $t(e,t,{ambientOcclusion:n=!0}={}){let r=new Zt(e,t,{color:V.line,strength:.9});return{passes:n?[en(e,t),r]:[r],edges:r}}function en(e,t){let n=new Qt(e,t,1,1,void 0,{radius:.5,samples:16});return n.blendIntensity=.5,n}var tn=class extends N{constructor(){super(),this.name=`RoomEnvironment`,this.position.y=-3.5;let e=new P;e.deleteAttribute(`uv`);let r=new m({side:1}),i=new m,a=new _(16777215,900,28,2);a.position.set(.418,16.199,.3),this.add(a);let o=new s(e,r);o.position.set(-.757,13.219,.717),o.scale.set(31.713,28.305,28.591),this.add(o);let c=new t(e,i,6),l=new n;l.position.set(-10.906,2.009,1.846),l.rotation.set(0,-.195,0),l.scale.set(2.328,7.905,4.651),l.updateMatrix(),c.setMatrixAt(0,l.matrix),l.position.set(-5.607,-.754,-.758),l.rotation.set(0,.994,0),l.scale.set(1.97,1.534,3.955),l.updateMatrix(),c.setMatrixAt(1,l.matrix),l.position.set(6.167,.857,7.803),l.rotation.set(0,.561,0),l.scale.set(3.927,6.285,3.687),l.updateMatrix(),c.setMatrixAt(2,l.matrix),l.position.set(-2.017,.018,6.124),l.rotation.set(0,.333,0),l.scale.set(2.002,4.566,2.064),l.updateMatrix(),c.setMatrixAt(3,l.matrix),l.position.set(2.291,-.756,-2.621),l.rotation.set(0,-.286,0),l.scale.set(1.546,1.552,1.496),l.updateMatrix(),c.setMatrixAt(4,l.matrix),l.position.set(-2.193,-.369,-5.547),l.rotation.set(0,.516,0),l.scale.set(3.875,3.487,2.986),l.updateMatrix(),c.setMatrixAt(5,l.matrix),this.add(c);let u=new s(e,nn(50));u.position.set(-16.116,14.37,8.208),u.scale.set(.1,2.428,2.739),this.add(u);let d=new s(e,nn(50));d.position.set(-16.109,18.021,-8.207),d.scale.set(.1,2.425,2.751),this.add(d);let f=new s(e,nn(17));f.position.set(14.904,12.198,-1.832),f.scale.set(.15,4.265,6.331),this.add(f);let p=new s(e,nn(43));p.position.set(-.462,8.89,14.52),p.scale.set(4.38,5.441,.088),this.add(p);let h=new s(e,nn(20));h.position.set(3.235,11.486,-12.541),h.scale.set(2.5,2,.1),this.add(h);let g=new s(e,nn(100));g.position.set(0,20,0),g.scale.set(1,.1,1),this.add(g)}dispose(){let e=new Set;this.traverse(t=>{t.isMesh&&(e.add(t.geometry),e.add(t.material))});for(let t of e)t.dispose()}};function nn(e){return new h({color:0,emissive:16777215,emissiveIntensity:e})}function rn(e){let t=null;return{get texture(){if(!t){let n=new ne(e),r=new tn;t=n.fromScene(r,.04).texture,r.dispose(),n.dispose()}return t},dispose(){t?.dispose(),t=null}}}var an={high:{pixelRatio:2,ambientOcclusion:!0,shadowMap:2048},low:{pixelRatio:1,ambientOcclusion:!1,shadowMap:1024}};function on(e=globalThis.matchMedia){return e?.(`(pointer: coarse)`).matches?`low`:`high`}export{at as _,At as a,oe as b,Et as c,ot as d,$e as f,nt as g,et as h,$t as i,st as l,rt as m,on as n,jt as o,Qe as p,rn as r,Tt as s,an as t,dt as u,it as v,Ze as y};