interface Permisos {
    Version: number; Pausa: boolean; Titulo: boolean; Url: boolean; Video: boolean;
    Dominios: string[]; Titulos: string[];
}
interface Vista {
    Id:number; Dominio:string; Visible:boolean; Titulo:string; Url:string; Audio:boolean; Video:boolean;
}

function filtrar(tab:browser.tabs.Tab, foco:number, p:Permisos):Vista|null {
    if (p.Pausa || tab.incognito || tab.id==null || tab.id<0 || !tab.url) return null;
    let u:URL;
    try { u=new URL(tab.url); } catch { return null; }
    if (u.protocol!=="https:" && u.protocol!=="http:") return null;
    const host=u.hostname.toLowerCase().replace(/\.$/,"");
    if (!host || p.Dominios.some(d=>host===d.toLowerCase() || host.endsWith("."+d.toLowerCase()))) return null;
    const titulo=(tab.title??"").replace(/[\u0000-\u001F\u007F-\u009F]/g," ");
    if (p.Titulos.some(t=>titulo.toLowerCase().includes(t.toLowerCase()))) return null;
    u.username=u.password=u.search=u.hash="";
    u.hostname=host;
    return {Id:tab.id,Dominio:host,Visible:tab.active && tab.windowId===foco && !tab.hidden,
        Titulo:p.Titulo?titulo.slice(0,300):"",Url:p.Url&&u.href.length<=2048?u.href:"",
        Audio:Boolean(tab.audible),Video:false};
}
