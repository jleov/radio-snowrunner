const fs=require('fs');
const defs=`<defs><linearGradient id="c" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#565d63"/><stop offset=".12" stop-color="#2b2f33"/><stop offset="1" stop-color="#101214"/></linearGradient>
<linearGradient id="p" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffcf7a"/><stop offset="1" stop-color="#ff9a1f"/></linearGradient>
<linearGradient id="k" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#9aa3a9"/><stop offset="1" stop-color="#2c3135"/></linearGradient></defs>`;
const bar=(x,h,w,b)=>`<rect x="${x}" y="${b-h}" width="${w}" height="${h}" rx="${w/5}" fill="#2a1500"/>`;
const g=`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">${defs}
<path d="M196 62 L222 12" stroke="#aab2b7" stroke-width="7" stroke-linecap="round"/><circle cx="222" cy="13" r="9" fill="#ff9a1f"/>
<rect x="8" y="56" width="240" height="176" rx="34" fill="url(#c)" stroke="#07080a" stroke-width="6"/>
<rect x="28" y="78" width="200" height="78" rx="14" fill="#07080a"/><rect x="34" y="84" width="188" height="66" rx="10" fill="url(#p)"/>
${[22,38,50,34,46,26,40,18].map((h,i)=>bar(47+i*21,h,14,143)).join('')}
<circle cx="62" cy="194" r="27" fill="#07080a"/><circle cx="62" cy="194" r="22" fill="url(#k)"/><path d="M62 194 L74 178" stroke="#ffb547" stroke-width="7" stroke-linecap="round"/>
${[0,1,2].map(i=>`<rect x="${104+i*42}" y="176" width="34" height="36" rx="8" fill="${i?'#4a5157':'#ffb547'}"/>`).join('')}</svg>`;
const s=`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" width="256" height="256">${defs}
<path d="M188 52 L216 16" stroke="#c3cacf" stroke-width="18" stroke-linecap="round"/>
<rect x="6" y="48" width="244" height="196" rx="38" fill="#33383d" stroke="#0a0b0d" stroke-width="10"/>
<rect x="32" y="74" width="192" height="76" rx="10" fill="url(#p)"/>
<circle cx="72" cy="196" r="28" fill="#dfe4e7"/><rect x="120" y="178" width="104" height="36" rx="10" fill="#ffb547"/></svg>`;
for(const[n,x]of[['grande',g],['chico',s]])fs.writeFileSync(n+'.html','<body style="margin:0;background:transparent">'+x);
