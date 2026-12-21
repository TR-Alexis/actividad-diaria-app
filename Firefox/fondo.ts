let enlace:browser.runtime.Port|undefined, politica:Permisos|undefined;
let serie=0, generacion=0, reintento=2000;
let timer:number|undefined, videoTimer:number|undefined;
let ultima="";
const videoVisible=`(() => !document.hidden && Array.from(document.querySelectorAll("video")).some(v=>{
    const r=v.getBoundingClientRect(),s=getComputedStyle(v);
    return !v.paused && !v.ended && v.readyState>=3 && v.videoWidth>0 &&
      r.width>0 && r.height>0 && r.right>0 && r.bottom>0 && r.top<innerHeight && r.left<innerWidth &&
      s.visibility==="visible" && Number(s.opacity)>0;
}))()`;

function actualizar() {
    const revision=++generacion;
    clearTimeout(videoTimer);
    if (!politica || politica.Pausa || !enlace) return;
    clearTimeout(timer);
    timer=window.setTimeout(()=>void leer(revision),25);
}
async function leer(revision:number) {
    const p=politica;
    if (!p || p.Pausa || !enlace || revision!==generacion) return;
    let tabs:Vista[]=[];
    try {
        const [ventana,todas]=await Promise.all([browser.windows.getLastFocused(),browser.tabs.query({})]);
        const foco=ventana.focused&&!ventana.incognito?ventana.id??-1:-1;
        tabs=todas.map(t=>filtrar(t,foco,p)).filter((t):t is Vista=>t!==null)
            .sort((a,b)=>Number(b.Visible)-Number(a.Visible)||a.Id-b.Id);
        let bytes=0;
        tabs=tabs.slice(0,2000).filter(t=>(bytes+=180+6*(t.Titulo.length+t.Url.length+t.Dominio.length))<900000);
        const visible=tabs.find(t=>t.Visible);
        if(visible && p.Video && generacion===revision) {
            try {
                const respuesta=await browser.tabs.executeScript(visible.Id,{code:videoVisible});
                visible.Video=respuesta[0]===true;
            } catch { visible.Video=false; }
        }
    } catch { tabs=[]; }
    if(generacion!==revision || politica!==p || !enlace) return;
    if(p.Video && tabs.some(t=>t.Visible)) videoTimer=window.setTimeout(actualizar,3000);
    const clave=JSON.stringify(tabs);
    if(ultima===clave) return;
    ultima=clave;
    enlace.postMessage({Version:p.Version,Serie:++serie,Tabs:tabs});
}
function conectar() {
    clearTimeout(timer);
    politica=undefined;
    generacion++;
    enlace?.disconnect();
    const puerto=browser.runtime.connectNative("mx.mitiempo");
    enlace=puerto;
    puerto.onMessage.addListener((mensaje:unknown)=>{
        if(enlace!==puerto) return;
        reintento=2000;
        politica=mensaje as Permisos;
        ultima="";
        actualizar();
    });
    puerto.onDisconnect.addListener(()=>{
        if(enlace!==puerto) return;
        enlace=undefined; politica=undefined; ultima=""; generacion++;
        clearTimeout(timer);
        timer=window.setTimeout(conectar,reintento);
        reintento=Math.min(reintento*2,60000);
    });
}
browser.tabs.onActivated.addListener(actualizar);
browser.tabs.onCreated.addListener(actualizar);
browser.tabs.onRemoved.addListener(actualizar);
browser.tabs.onAttached.addListener(actualizar);
browser.tabs.onDetached.addListener(actualizar);
browser.tabs.onUpdated.addListener((_,c)=>{
    if(c.url!==undefined || c.audible!==undefined || c.status!==undefined ||
       c.title!==undefined && (politica?.Titulo || politica?.Titulos.length)) actualizar();
});
browser.windows.onFocusChanged.addListener(actualizar);
browser.windows.onRemoved.addListener(actualizar);
browser.browserAction.onClicked.addListener(conectar);
conectar();
