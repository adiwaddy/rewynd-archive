import{isVbucksPack as V,mostHeld as re,roomFor as ae,storeOpenFor as se}from"../../store/staffvbucks.js";import P from"node:crypto";import ie from"node:fs";import ce from"express";import{requireAuth as E}from"../../accounts/auth.js";import{isActiveBan as de}from"../../accounts/bans.js";import{inBuild as j}from"../../builds/context.js";import{purchaseCatalogEntry as pe}from"../mcp/commands/PurchaseCatalogEntry.js";import{McpError as fe,sendError as y}from"../../errors.js";import{log as K}from"../../log.js";import{httpsProxied as L,requestAddress as le,sentToHost as ue}from"../../network.js";import{openSession as O}from"../../profiles/session.js";import{balanceOf as me}from"../rewynd/minigames.js";import{catalogServiceOffer as G,grantRealMoneyOffer as he,hasCurrencyStore as ge,offerBlocked as be,resolveStoreOffer as F,ownsPack as xe}from"../../store/currency.js";import{codeProblems as ye}from"../../store/purchasecodes.js";import{notifyProfiles as we}from"../mcp/profile.js";function ve(t,n){const s=L(t);return s?`https:///${s.host}/purchase`:`http:///${ue(t)??n.directHost(t)}/purchase`}const ke="!ProdAltDomains=ClearArray",Ie=t=>`"${String(t).replace(/\\/g,"\\\\").replace(/"/g,'\\"')}"`;function Je(t,n,{build:s,enabled:p}){return!p||!ge(s)?"":["[EpicPurchaseFlow]",`Prod=${Ie(ve(t,n))}`,ke,""].join(`\r
`)}const X=15;function Ce(t){const n=String(t??"").split("#")[0],s=n.indexOf("?"),p=s<0?n:n.slice(0,s);return/^https?:\/{2,3}[^/?#\\]+\/purchase\/?$/i.test(p)?new URLSearchParams(s<0?"":n.slice(s+1)):null}function $e(t){const n=Ce(t.redirectUrl)??new URLSearchParams(String(t.redirectUrl??"").split("#")[0].split("?")[1]??"");for(const[s,p]of Object.entries(t))s!=="exchangeCode"&&s!=="redirectUrl"&&typeof p=="string"&&!n.has(s)&&n.append(s,p);return n.get("offers")?n:(K("Purchase",`the purchase flow's sign-in names no offer to buy (redirectUrl ${JSON.stringify(String(t.redirectUrl??"").slice(0,300))})`),null)}const Se=1e3,Be=20,Te=15*6e4,Ae=5,Ee=30;function Oe(t){try{return decodeURIComponent(t)}catch{return t}}function Re(t){return Object.fromEntries(String(t.get("cookie")??"").split(";").map(n=>n.trim().split("=")).filter(([n,s])=>n&&s!==void 0).map(([n,...s])=>[n,Oe(s.join("="))]))}function Q(t,n){const s=Re(t),[p,B]=(t.get("authorization")??"").split(" "),C=Object.entries(s).find(([l])=>/^EPIC_BEARER_TOKEN(_GD|_STAGE|_CI)?$/.test(l))?.[1]??(p?.toLowerCase()==="bearer"?B:void 0);if(C!==void 0)return n.find(C)?.accountId??null}const I=t=>String(t).replace(/[&<>"']/g,n=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"})[n]);function W(t,n){t.set({"Cache-Control":"no-store","Referrer-Policy":"no-referrer","X-Frame-Options":"DENY","X-Content-Type-Options":"nosniff","Content-Security-Policy":`default-src 'none'; style-src 'nonce-${n}'; script-src 'nonce-${n}'; connect-src 'self'; img-src 'self'; font-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'`})}function w(t,n,s,p,B=P.randomBytes(16).toString("base64"),C=!1){W(t,B),t.status(n).type("html").send(`<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>${I(s)}</title>
<style nonce="${B}">
*{box-sizing:border-box}body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;background:radial-gradient(ellipse at 70% 0,#163445,transparent 60%),radial-gradient(ellipse at 10% 100%,#36172a,transparent 52%),#080f17;color:#fff;font:16px/1.45 "Segoe UI",sans-serif}
main{width:480px;max-width:94vw;background:#111c29;border:1px solid #344456;border-radius:18px;padding:32px;box-shadow:0 24px 80px #0008}
header{display:flex;justify-content:space-between;align-items:center;padding-bottom:21px;border-bottom:1px solid #33414e;font:bold italic 23px "Arial Black",sans-serif;letter-spacing:-1px}header span{font:700 11px "Segoe UI";letter-spacing:2px;color:#ff8593}
h1{font:italic 900 30px/1.1 "Arial Black",sans-serif;margin:25px 0 8px;text-transform:uppercase}p{margin:8px 0;color:#bfd1df;overflow-wrap:break-word}
.price{display:flex;align-items:center;font-size:26px;font-weight:750;letter-spacing:-.5px;margin:22px 0;padding:16px;background:#0a1420;border-radius:12px}
.coin{display:inline-block;margin-right:12px;width:33px;height:33px;text-align:center;font:900 22px/27px Arial;border-radius:50%;border:3px solid #cafaff;color:white;background:linear-gradient(145deg,#87eaff,#186db8);box-shadow:inset 0 0 0 2px #358bba,0 0 17px #51cffa4d;text-shadow:0 2px #256693}
input,button{width:100%;padding:15px;border-radius:10px;font:700 16px "Segoe UI"}input{margin-bottom:12px;background:#091320;color:white;border:1px solid #526985}button{border:0;background:#ff5064;color:white;cursor:pointer}button:hover,button:focus{background:#e53450}button[disabled]{opacity:.6;cursor:default}.note{font-size:13px;color:#abbecf;text-align:center;margin:16px 0 0}.error{color:#ff939d}
@font-face{font-family:"Display";src:url(/purchase/art/display.woff2) format("woff2")}
.co{position:relative;width:100%;max-width:none;height:100vh;min-height:560px;padding:0;border:0;border-radius:0;box-shadow:none;overflow:hidden;display:flex;align-items:stretch;color:#fff;background:radial-gradient(ellipse at 34% 58%,#7ff3ff 0,#2ccdf0 26%,#0d9fdf 58%,#0668bd 100%)}
.co:before{content:"";position:absolute;left:-10%;top:-30%;width:34%;height:170%;background:linear-gradient(90deg,transparent,#ffffff1c,transparent);transform:rotate(18deg)}
.co .art{flex:1 1 auto;min-width:0;position:relative;display:flex;flex-direction:column;align-items:center;justify-content:center;padding:70px 24px 24px}
.co .art img{max-width:86%;max-height:62vh;animation:rise .55s cubic-bezier(.2,1.3,.4,1) both}.brand{position:absolute;left:38px;top:26px;padding:7px 18px 5px;background:#10135f;color:#fff;font:25px/1 "Display","Arial Black",sans-serif;letter-spacing:.5px;transform:skewX(-8deg)}.brand span{margin-left:10px;color:#ffee2a}
.co .big{margin-top:12px;font:84px/1 "Display","Arial Black",sans-serif;letter-spacing:1px;transform:skewX(-8deg);text-shadow:0 5px 0 #0a4b93,0 9px 22px #06386f80}.co .big small{margin-left:14px;font-size:42px;color:#ffee2a}
.co .side{position:relative;z-index:1;flex:0 0 460px;margin:26px 34px 26px 0;padding:26px 30px 28px;display:flex;flex-direction:column;overflow:auto;background:linear-gradient(180deg,#0b5fb4e8,#0a4796ec);box-shadow:inset 0 0 0 2px #49c8ff66,0 14px 40px #04264f66}
.co .steps{display:flex;margin:0 0 22px}.co .steps div{flex:1;padding:9px 0 7px;background:#083a80;text-align:center;font:18px/1 "Display","Arial Black",sans-serif;letter-spacing:.6px;color:#74aee6;transform:skewX(-8deg)}.co .steps div+div{margin-left:6px}.co .steps .on{background:#fff;color:#10135f}
.co h1{font:42px/1.08 "Display","Arial Black",sans-serif;letter-spacing:.4px;margin:0;text-transform:none}.co p{margin:6px 0 0;color:#c9ebff;font-weight:600}.nb{white-space:nowrap}.co .step{display:none;flex:1 1 auto;flex-direction:column}.co .step.on{display:flex;animation:slide .22s ease-out both}
.co ul{margin:18px 0 0;padding:4px 18px;list-style:none;background:#07377a99}.co li{display:flex;justify-content:space-between;padding:12px 0;border-bottom:1px solid #3c8fd04d;color:#bfe4ff;font-size:16px;font-weight:600}.co li:last-child{border:0}.co li b{color:#fff;font-weight:700;text-align:right;margin-left:16px;overflow-wrap:anywhere}.co .off{color:#ffee2a}
.co .total{display:flex;align-items:flex-end;justify-content:space-between;margin-top:18px;font:26px/1 "Display","Arial Black",sans-serif}.co .total b{font-weight:400;font-size:58px;line-height:.9;color:#ffee2a;text-shadow:0 4px 0 #06356f}
.co .foot{margin-top:auto;padding-top:22px;display:flex}.co button,.over button{flex:1;position:relative;overflow:hidden;padding:15px 10px 12px;border-radius:0;font:34px/1 "Display","Arial Black",sans-serif;letter-spacing:.6px;text-transform:uppercase;color:#14184f;background:linear-gradient(100deg,#f7e600 0,#f7e600 24%,#fffb9a 24%,#fff96b 52%,#f7e600 52%);box-shadow:inset 0 0 0 4px #fffcb0,0 6px 0 #06356f80;transform:skewX(-6deg);transition:transform .1s}
.co button:hover,.co button:focus,.over button:hover,.over button:focus{outline:0;transform:skewX(-6deg) scale(1.03);background:linear-gradient(100deg,#fff200 0,#fff200 24%,#fffdc4 24%,#fffb8c 52%,#fff200 52%)}.co button:active{transform:skewX(-6deg) scale(.98)}
.co button.back{flex:0 0 128px;margin-right:14px;color:#fff;font-size:24px;background:#0a2f74;box-shadow:inset 0 0 0 3px #3fb7f5}.co button.back:hover,.co button.back:focus{background:#1246a0}.co .note{margin:14px 0 0;color:#9fd3f7;font-size:13px}
.over{display:none;position:fixed;z-index:2;left:0;top:0;right:0;bottom:0;background:#05235cf0;align-items:center;justify-content:center;text-align:center}.over.on{display:flex;animation:fade .2s ease-out both}.over .in{width:520px;max-width:92vw}.over h1{margin:20px 0 4px;font-size:64px}.over img{display:none;max-width:320px;max-height:220px;margin:0 auto -18px}
.spin{width:70px;height:70px;margin:0 auto;border-radius:50%;border:8px solid #0b4fa0;border-top-color:#ffee2a;animation:turn .8s linear infinite}.over.done .spin,.over.bad .spin{display:none}.over.done img{display:block;animation:pop .5s ease-out both}
.over .sum{display:none;margin:18px 0 26px}.over .sum b{display:inline-block;font:400 78px/1 "Display","Arial Black",sans-serif;transform:skewX(-8deg);text-shadow:0 5px 0 #041a45}.over .sum span{display:block;margin-top:6px;color:#ffee2a;font-size:20px;font-weight:700}.over.done .sum.has{display:block}.over button{display:none;margin:22px auto 0;width:340px}.over.done button,.over.bad button{display:block}
@keyframes rise{from{opacity:0;transform:translateY(40px) scale(.86)}}@keyframes slide{from{opacity:0;transform:translateX(26px)}}@keyframes fade{from{opacity:0}}@keyframes turn{to{transform:rotate(360deg)}}@keyframes pop{from{opacity:0;transform:scale(.5)}65%{transform:scale(1.1)}}
@media(max-width:1000px){.co .side{flex-basis:390px;margin:18px 18px 18px 0;padding:20px 22px}.co .big{font-size:58px}.co .big small{font-size:30px}.co h1{font-size:34px}}@media(max-height:640px){.co .side{margin-top:14px;margin-bottom:14px;padding-top:18px;padding-bottom:18px}.co li{padding:9px 0}.co .steps{margin-bottom:14px}}
</style></head><body>${C?p:`<main><header>REWYND<span>STORE</span></header>${p}</main>`}</body></html>`)}const Ue=new URL("./checkout/",import.meta.url),H=new Map,De={webp:"image/webp",woff2:"font/woff2"};function Pe(t){return H.has(t)||H.set(t,ie.readFileSync(new URL(t,Ue))),H.get(t)}const J=t=>t>=13500?13500:t>=7500?7500:t>=2800?2800:1e3,Z=(t,n)=>`${(t/100).toFixed(2)} ${n}`;function Ze(t){const{tokens:n,accounts:s,profiles:p,settings:B,checkouts:C}=t,l=ce.Router(),v=new Map,M=r=>B?.get?.()?.vbuckPacks===!0||V(r?.offer)&&se(r.accountId),_=()=>B?.get?.()?.purchaseMode==="code",A=new Map,ee=(r,e)=>[[`account:${e}`,Ae],[`address:${le(r)}`,Ee]],te=(r,e)=>r.map(([o,c])=>({record:A.get(o),max:c})).filter(({record:o,max:c})=>o&&o.resetAt>e&&o.count>=c).map(({record:o})=>o.resetAt).sort((o,c)=>c-o)[0];function oe(r,e){if(A.size>1e3)for(const[o,c]of A)c.resetAt<=e&&A.delete(o);for(const[o]of r){const c=A.get(o);!c||c.resetAt<=e?A.set(o,{count:1,resetAt:e+Te}):c.count+=1}}const q=({offer:r,accountId:e,packBuild:o})=>o?j(o,()=>xe(r,O(p,e,{setUp:!1}).profile("athena").profile)?"You own this pack. Find the items in your Locker.":null):be(r,O(p,e).profile("profile0").profile);function ne(r){for(const[e,o]of v)o.expires<=r&&v.delete(e)}const N=(r,e)=>{const o=[r.query.id??[]].flat().map(String).slice(0,50),c={};for(const u of o){const f=F(u);if(f?.packBuild){const b=q(f)?f.offer.title+" \u2022 OWNED":f.offer.title;c[u]=G(u,{offer:{...f.offer,title:b,currencyCode:"V-Bucks\xA0",price:f.offer.price*100}})}else f&&M(f)&&(c[u]=G(u,V(f.offer)&&!_()?{offer:{...f.offer,price:0}}:f))}e.json(c)};l.get("/catalog/api/shared/bulk/offers",E(n),N),l.get("/api/shared/bulk/offers",E(n),N),l.get("/catalog/api/shared/namespace/:namespace/bulk/offers",E(n),N),l.get("/api/shared/namespace/:namespace/bulk/offers",E(n),N);const Y=(r,e)=>e.json({lineOffers:[]});return l.post("/priceengine/api/shared/offers/price",E(n),Y),l.post("/api/shared/offers/price",E(n),Y),l.get(["/purchase","/purchase/console"],(r,e)=>{const o=F(r.query.offers);if(!o?.packBuild&&!M(o))return w(e,403,"Store closed","<h1>V-Bucks packs are off</h1><p>This server's admin has turned the Store tab's V-Bucks packs off.</p>");if(!o||!s.get(o.accountId))return w(e,400,"Unknown offer",'<h1>Unknown offer</h1><p class="error">Close this window and open the Store again.</p>');const c=Q(r,n);if((o.packBuild||c!==void 0)&&c!==o.accountId)return w(e,403,"Wrong account",`<h1>Wrong account</h1><p class="error">This offer is another account's.</p>`);const u=q(o);if(u)return w(e,409,"Already bought",`<h1>Already bought</h1><p class="error">${I(u)}</p>`);const f=Date.now();ne(f);const b=[...v].filter(([,g])=>g.accountId===o.accountId);for(const[g]of b.slice(0,Math.max(0,b.length-Be+1)))v.delete(g);if(v.size>=Se)return w(e,503,"Busy","<h1>Try again shortly</h1>");const a=r.path.replace(/\/$/,"").toLowerCase()==="/purchase/console";a&&C.open(o.accountId,o.offer.offerId);const i=P.randomBytes(24).toString("base64url");v.set(i,{accountId:o.accountId,offerId:o.offer.offerId,appStoreId:r.query.offers,onConsole:a,expires:f+X*6e4});const T=P.randomBytes(16).toString("base64"),{offer:x}=o,R=!o.packBuild&&_(),U=o.packBuild?`<div class="price"><span aria-hidden="true" class="coin">V</span>1,500 V-Bucks</div>
<form id="buy" method="post" action="/purchase/complete"><input type="hidden" name="purchaseId" value="${i}"><button id="go" type="submit">Spend 1,500 V-Bucks</button></form>
<p class="note" id="status">Cosmetics only. No real money will be charged.</p>`:R?`<div class="price">${I(Z(x.price,x.currencyCode))}</div>
<form id="buy" method="post" action="/purchase/complete"><input type="hidden" name="purchaseId" value="${i}"><input id="code" name="code" type="text" maxlength="64" autocomplete="off" spellcheck="false" placeholder="Enter your code" required><button id="go" type="submit">Redeem code</button></form>
<p class="note" id="status">Enter a promo code to get this offer.</p>`:"",k=s.get(o.accountId).displayName??"",$=`<script nonce="${T}">
(function () {
  var form = document.getElementById("buy"), go = document.getElementById("go"), status = document.getElementById("status"), code = document.getElementById("code");
  var bridge = window.ue && window.ue.purchaseflow;
  form.addEventListener("submit", function (event) {
    event.preventDefault();
    go.disabled = true;
    status.className = "note";
    status.textContent = code ? "Checking your code..." : "Placing your order...";
    var request = new XMLHttpRequest();
    request.open("POST", "/purchase/complete");
    request.setRequestHeader("Content-Type", "application/x-www-form-urlencoded");
    request.onload = function () {
      var answer = null;
      try { answer = JSON.parse(request.responseText); } catch (e) {}
      if (request.status === 200 && answer && answer.approved) {
        location.href = "/purchase/done";
        return;
      }
      if (request.status !== 200 || !answer || !answer.receipt) {
        status.textContent = (answer && answer.errorMessage) || "The purchase failed.";
        status.className = "note error";
        if (code) go.disabled = false;
        return;
      }
      status.textContent = answer.cosmeticPack ? "Owned \u2022 Added to your Locker." : "Done! Your V-Bucks are in your account.";
      if (bridge) {
        try { bridge.receipt(answer.receipt); } catch (e) {}
        setTimeout(function () { try { bridge.requestclose(""); } catch (e) {} }, 1500);
      }
    };
    request.onerror = function () { status.textContent = "The purchase failed."; status.className = "note error"; go.disabled = false; };
    request.send("purchaseId=" + encodeURIComponent(form.purchaseId.value) + (code ? "&code=" + encodeURIComponent(code.value) : ""));
  });
})();
</script>`;if(!U){const g=I(Z(x.price,x.currencyCode)),m=Number(/_mtx_(\d+)$/.exec(x.offerId)?.[1]??0);let d;try{d=m?me(O(p,o.accountId)):void 0}catch{}const h=x.title.replace(/^RewyndHQ - /,""),S=D=>D.toLocaleString("en-US");return w(e,200,"Checkout",`<main class="co"><div class="art"><div class="brand">REWYND<span>STORE</span></div><img alt="" src="/purchase/art/${J(m)}.webp">${m?`<div class="big">${S(m)}<small>V-BUCKS</small></div>`:""}</div>
<div class="side"><div class="steps"><div id="tab1" class="on">YOUR ORDER</div><div id="tab2">CONFIRM</div></div>
<div class="step on" id="step1"><h1>${I(h).replace("V-Bucks",'<span class="nb">V-Bucks</span>')}</h1><p>It's free. Nothing to fill in, and nothing is ever charged.</p>
<ul><li>Price<b><s>${g}</s></b></li><li>Rewynd discount<b class="off">-100%</b></li></ul><div class="total">Total<b>FREE</b></div>
<div class="foot"><button id="next" type="button">Continue</button></div></div>
<form class="step" id="buy" method="post" action="/purchase/complete"><input type="hidden" name="purchaseId" value="${i}"><h1>Confirm your order</h1><p>Does this look right?</p>
<ul><li>Account<b>${I(k)}</b></li><li>Order<b>${I(h)}</b></li>${d===void 0?"":`<li>You have<b>${S(d)} V-Bucks</b></li><li>After this order<b>${S(d+m)} V-Bucks</b></li>`}</ul><div class="total">Total<b>FREE</b></div>
<div class="foot"><button class="back" id="back" type="button">Back</button><button id="go" type="submit">Get it free</button></div><p class="note">Simulated: no money changes hands.</p></form></div>
<div class="over" id="over"><div class="in"><div class="spin"></div><img alt="" src="/purchase/art/${J(m)}.webp"><h1 id="head">One moment...</h1><p id="status">Adding it to your account.</p><div class="sum${d===void 0?"":" has"}"><b id="sum">${S(d??0)}</b><span>+${S(m)} V-Bucks</span></div><button id="close" type="button">Back to the game</button></div></div></main>
<script nonce="${T}">
(function () {
  var by = function (id) { return document.getElementById(id); };
  var form = by("buy"), over = by("over"), bridge = window.ue && window.ue.purchaseflow, sent = false, from = ${d??0}, add = ${m};
  function step(second) {
    by("step1").className = second ? "step" : "step on"; form.className = second ? "step on" : "step";
    by("tab1").className = second ? "" : "on"; by("tab2").className = second ? "on" : "";
    by(second ? "go" : "next").focus();
  }
  function leave() { if (bridge) { try { bridge.requestclose(""); } catch (e) {} } else over.className = "over"; }
  function failed(words) { over.className = "over on bad"; by("head").textContent = "That didn't work"; by("status").textContent = words; }
  function countUp() {
    var start = Date.now();
    (function tick() {
      var part = Math.min(1, (Date.now() - start) / 1100);
      by("sum").textContent = String(Math.round(from + add * (1 - Math.pow(1 - part, 3)))).replace(/\\B(?=(\\d{3})+$)/g, ",");
      if (part < 1) setTimeout(tick, 16);
    })();
  }
  by("next").onclick = function () { step(true); };
  by("back").onclick = function () { step(false); };
  by("close").onclick = leave;
  form.addEventListener("submit", function (event) {
    event.preventDefault();
    if (sent) return;
    sent = true;
    over.className = "over on";
    var request = new XMLHttpRequest(), began = Date.now();
    request.open("POST", "/purchase/complete");
    request.setRequestHeader("Content-Type", "application/x-www-form-urlencoded");
    request.onload = function () {
      var answer = null;
      try { answer = JSON.parse(request.responseText); } catch (e) {}
      if (request.status === 200 && answer && answer.approved) { location.href = "/purchase/done"; return; }
      if (request.status !== 200 || !answer || !answer.receipt) { failed((answer && answer.errorMessage) || "The purchase failed. Close this window and try again."); return; }
      // The game is told at once, whatever becomes of this window.
      if (bridge) { try { bridge.receipt(answer.receipt); } catch (e) {} }
      setTimeout(function () {
        over.className = "over on done";
        by("head").textContent = "Thank you!";
        by("status").textContent = add ? "Your V-Bucks are in your account." : "It's in your account.";
        by("close").focus();
        countUp();
        setTimeout(leave, 7000);
      }, Math.max(0, 700 - (Date.now() - began)));
    };
    request.onerror = function () { failed("The backend couldn't be reached. Close this window and try again."); };
    request.send("purchaseId=" + encodeURIComponent(form.purchaseId.value));
  });
})();
</script>`,T,!0)}w(e,200,R?"Redeem code":"Complete purchase",`<h1>${I(x.title)}</h1>
<p>${I(k)}</p>
${U}
${$}`,T)}),l.get("/purchase/art/:name",(r,e)=>{if(!/^(?:1000|2800|7500|13500)\.webp$|^display\.woff2$/.test(r.params.name))return e.status(404).end();e.set({"Cache-Control":"max-age=86400","X-Content-Type-Options":"nosniff"}).type(De[r.params.name.split(".")[1]]).send(Pe(r.params.name))}),l.get("/purchase/done",(r,e)=>w(e,200,"Done","<h1>Done!</h1><p>Close this page to get your V-Bucks.</p>")),l.get("/exchange",(r,e)=>{const o=$e(r.query),c=t.exchangeCodes?.redeem(String(r.query.exchangeCode??"")),u=c&&s.get(c.accountId);if(!o)return w(e,400,"Unknown page",'<h1>Unknown page</h1><p class="error">Close this window and open the Store again.</p>');if(!u||de(u.banned))return w(e,400,"Sign-in expired",'<h1>Sign-in expired</h1><p class="error">Close this window and open the Store again.</p>');const{access_token:f}=n.issueAccess(c.clientId,u,"exchange_code",X*60),b=L(r)||r.socket?.encrypted?"; Secure":"";W(e,P.randomBytes(16).toString("base64")),e.set("Set-Cookie",`EPIC_BEARER_TOKEN=${f}; Path=/purchase; Max-Age=${X*60}; HttpOnly; SameSite=Lax${b}`);const a=o.toString();e.redirect(302,`/purchase${a?`?${a}`:""}`)}),l.post("/purchase/complete",(r,e)=>{const o=r.get("origin"),c=r.get("sec-fetch-site"),u=[r.get("host"),L(r)?.host].filter(Boolean);if(!((o===void 0||u.some(d=>o===`http://${d}`||o===`https://${d}`))&&(c===void 0||c==="same-origin")))return y(e,403,"errors.com.rewyndinc.common.missing_permission","Purchases are completed from the purchase page only");const b=String(r.body?.purchaseId??""),a=v.get(b),i=a&&F(a.appStoreId),T=!i?.packBuild&&_();if(T||v.delete(b),!a||a.expires<=Date.now())return y(e,400,"errors.com.rewyndinc.purchase.expired","This purchase page has expired. Close it and buy again from the Store.");if(!M(i)&&!i?.packBuild||!i||i.accountId!==a.accountId||!s.get(a.accountId))return y(e,403,"errors.com.rewyndinc.purchase.not_available","This offer isn't available");const x=Q(r,n);if((i.packBuild||x!==void 0)&&x!==a.accountId)return y(e,403,"errors.com.rewyndinc.common.missing_permission","This offer is another account's");const R=q(i);if(R)return y(e,409,"errors.com.rewyndinc.purchase.already_owned",R.replace(/\.$/,""));if(a.onConsole&&C.isApproved(a.accountId,a.offerId))return e.set("Cache-Control","no-store").json({approved:!0});const U=V(i.offer)?i.offer.grants.reduce((d,{quantity:h})=>d+h,0):0;if(U>0&&U>ae(O(p,a.accountId)))return y(e,409,"errors.com.rewyndinc.purchase.not_available",`The game holds ${re.toLocaleString("en-US")} V-Bucks at most. Spend some first.`);let k=null;if(T){const d=String(r.body?.code??"").trim().slice(0,100);if(!d)return y(e,400,"errors.com.rewyndinc.purchase.code_required","Enter a code to get this offer.");const h=Date.now(),S=ee(r,a.accountId),D=te(S,h);if(D)return e.set("Retry-After",String(Math.ceil((D-h)/1e3))),y(e,429,"errors.com.rewyndinc.common.throttled",`Too many wrong codes. Try again in ${Math.ceil((D-h)/6e4)} minutes.`);const z=t.purchaseCodes.claim(d,{offerId:i.offer.offerId,accountId:a.accountId,now:h});if(z.problem)return oe(S,h),y(e,400,"errors.com.rewyndinc.purchase.invalid_code",ye[z.problem]);k=z.id,v.delete(b)}if(a.onConsole)return C.approve(a.accountId,a.offerId,k),e.set("Cache-Control","no-store").json({approved:!0});const $=P.randomUUID().replaceAll("-","").toUpperCase(),g=i.packBuild?j(i.packBuild,()=>O(p,a.accountId,{setUp:!1})):O(p,a.accountId);let m;try{i.packBuild?j(i.packBuild,()=>{const d=[];pe({req:{body:{offerId:i.offer.offerId,currency:"MtxCurrency",expectedPrice:1500}},session:g,notifications:d,context:t}),m=i.offer.itemGrants,g.commit()}):(m=he(g,i.offer),g.commit())}catch(d){if(i.packBuild&&d instanceof fe)return y(e,409,d.errorCode,d.message);throw k&&t.purchaseCodes.release(k,a.accountId),d}t.receipts?.add(a.accountId,{appStore:"EpicPurchasingService",appStoreId:a.appStoreId,receiptId:$,receiptInfo:$,...i.offer.cosmetics?{granted:m}:{}}),we(t,g),K("Store",`${a.accountId} bought ${i.offer.offerId}${k?` with a code (${k})`:""} (${m.map(({templateId:d,quantity:h})=>`${h} ${d}`).join(", ")}), transaction ${$}`),e.set("Cache-Control","no-store").json({cosmeticPack:!!i.packBuild,receipt:{TransactionState:"Purchased",TransactionId:$,Offers:[{OfferNamespace:"fn",OfferId:a.appStoreId,Quantity:1,Items:[{ItemId:i.offer.offerId,EntitlementId:$,ValidationInfo:$}]}]}})}),l}export{$e as exchangeQuery,Ie as iniQuoted,Je as purchaseFlowSection,ve as purchaseFlowUrl,Ce as purchaseQuery,Ze as purchaseRoutes};
