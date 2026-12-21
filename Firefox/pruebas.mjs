import test from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import {readFileSync} from 'node:fs';

const codigo=readFileSync("dist/fondo.js","utf8").split("let enlace")[0];
const filtrar=vm.runInNewContext(codigo+"\nfiltrar",{URL});
const base={active:true,windowId:2,id:8,url:"https://nombre:clave@ejemplo.mx/ruta?privado#dato",title:"TÍTULO"};
const politica={Version:1,Pausa:false,Dominios:["secreto.mx"],Titulos:["ocultar"]};
test("privada, interna, excluida y pausa",()=>{
    for(const cambio of [{incognito:true},{url:"about:config"},{url:"https://sub.secreto.mx./"},{title:"Ocultar esta"}])
        assert.equal(filtrar({...base,...cambio},2,politica),null);
    assert.equal(filtrar(base,2,{...politica,Pausa:true}),null);
});
test("dominio por defecto, foco y limpieza de URL",()=>{
    const t=filtrar(base,3,politica);
    assert.equal(t.Visible,false);
    assert.equal(t.Dominio,"ejemplo.mx");
    assert.equal(t.Titulo+t.Url,"");
    const u=filtrar(base,2,{...politica,Url:true,Titulo:true});
    assert.equal(u.Visible,true);
    assert.equal(u.Url,"https://ejemplo.mx/ruta");
    assert.equal(u.Titulo,base.title);
});

test("sesión simulada con pestañas existentes, video, navegación, cambio de ventana y pausa",async()=>{
    function evento(){
        const callbacks=[];
        return {addListener:fn=>callbacks.push(fn), disparar:(...args)=>callbacks.forEach(fn=>fn(...args))};
    }
    const mensajes=[];
    const puerto={onMessage:evento(),onDisconnect:evento(),postMessage:m=>mensajes.push(m)};
    let lista=[base,{...base,id:9,incognito:true,url:"https://privada-marca.test/"},
        {...base,id:10,active:false,audible:true,url:"https://secreto.mx/datos"}];
    let ventana={focused:true,id:2};
    const tabs={
        onActivated:evento(),onCreated:evento(),onRemoved:evento(),onAttached:evento(),onDetached:evento(),onUpdated:evento(),
        query:async()=>lista,executeScript:async()=>[true]
    };
    const browser={tabs,windows:{getLastFocused:async()=>ventana,onFocusChanged:evento(),onRemoved:evento()},
        runtime:{connectNative:()=>puerto},browserAction:{onClicked:evento()}};
    let pendiente;
    const window={setTimeout:(f,ms)=>{if(ms===25)pendiente=f;return ms;}};
    const avanzar=async()=>{const f=pendiente; pendiente=null; f?.();await new Promise(r=>setImmediate(r));};
    vm.runInNewContext(readFileSync("dist/fondo.js","utf8"),{URL,window,clearTimeout:()=>{},browser});
    puerto.onMessage.disparar({...politica,Video:true});
    await avanzar();
    assert.equal(mensajes.length,1);
    assert.equal(mensajes[0].Tabs.length,1);
    assert.equal(mensajes[0].Tabs[0].Video,true);
    tabs.onActivated.disparar();
    await avanzar();
    assert.equal(mensajes.length,1);
    lista[0]={...base,url:"https://otro.test/"};
    tabs.onUpdated.disparar(8,{url:lista[0].url});
    await avanzar();
    assert.equal(mensajes.at(-1).Tabs[0].Dominio,"otro.test");
    ventana={focused:false,id:3};
    browser.windows.onFocusChanged.disparar(3);
    await avanzar();
    assert.equal(mensajes.at(-1).Tabs[0].Visible,false);
    assert.equal(mensajes.at(-1).Tabs[0].Video,false);
    lista=[];
    tabs.onRemoved.disparar(8);
    await avanzar();
    assert.equal(mensajes.at(-1).Tabs.length,0);
    puerto.onMessage.disparar({...politica,Pausa:true});
    lista=[base];
    tabs.onCreated.disparar(base);
    await avanzar();
    assert.equal(mensajes.length,4);
    assert.doesNotMatch(JSON.stringify(mensajes),/privada-marca|secreto.mx|clave|TÍTULO/);
});
