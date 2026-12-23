/* Rapid ASCII ripples: packed 16-bit height + previous-height ping-pong simulation.
   WebGL 1, RGBA8 render targets; no float-texture extension or external dependency. */
(() => {
  'use strict';
  const canvas = document.getElementById('water');
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  let gl, simulation, display, quad, targets = [], size = [1, 1], front = 0;
  let paused = reduced.matches, visible = !document.hidden, lost = false, failed = false;
  let frame = 0, previous = 0, elapsed = 0, accumulator = 0, lastPointer = 0;
  let lastRender = 0, quality = 1, slowFrames = 0;
  let cssWidth = innerWidth, cssHeight = innerHeight;
  const drops = [];
  const vertex = `attribute vec2 aPosition; varying vec2 vUV;
    void main(){vUV=aPosition*.5+.5;gl_Position=vec4(aPosition,0.,1.);}`;
  const packing = `
    float unpack16(vec2 p){return (dot(floor(p*255.+.5),vec2(256.,1.))-32768.)/32767.;}
    vec2 pack16(float h){float n=floor(clamp(h,-1.,1.)*32767.+32768.+.5);return vec2(floor(n/256.),mod(n,256.))/255.;}
  `;
  const sim = `precision highp float; varying vec2 vUV;
    uniform sampler2D uState; uniform vec2 uTexel; uniform float uAspect;
    uniform vec4 uDrops[4]; ${packing}
    float heightAt(vec2 p){return unpack16(texture2D(uState,p).rg);}
    void main(){
      vec4 state=texture2D(uState,vUV);float h=unpack16(state.rg),old=unpack16(state.ba);
      float neighbors=heightAt(vUV+vec2(uTexel.x,0.))+heightAt(vUV-vec2(uTexel.x,0.))
        +heightAt(vUV+vec2(0.,uTexel.y))+heightAt(vUV-vec2(0.,uTexel.y));
      float next=(neighbors*.5-old)*.992;
      for(int i=0;i<4;i++){
        vec2 delta=vUV-uDrops[i].xy;delta.x*=uAspect;
        next+=uDrops[i].z*exp(-dot(delta,delta)/max(.000001,uDrops[i].w));
      }
      vec2 edge=min(vUV,1.-vUV);next*=smoothstep(0.,.035,min(edge.x,edge.y));
      gl_FragColor=vec4(pack16(next),pack16(h));
    }`;
  // Display only actual glyph masks: simulation controls character density/color,
  // not reflective water lighting. The atlas uses the locally hosted Departure Mono.
  const render = `precision highp float; varying vec2 vUV;
    uniform sampler2D uState; uniform sampler2D uGlyphs;
    uniform vec2 uTexel; uniform vec2 uResolution;
    uniform float uTime; uniform float uScroll; ${packing}
    float field(vec2 uv){return unpack16(texture2D(uState,uv).rg);}
    void main(){
      vec2 grid=uResolution/vec2(9.,15.);
      vec2 cell=floor(vUV*grid);
      vec2 center=(cell+.5)/grid;
      vec2 local=fract(vUV*grid);
      vec2 p=(center-.5)*vec2(uResolution.x/uResolution.y,1.);
      float h=field(center);
      float dx=field(center+vec2(uTexel.x,0.))-field(center-vec2(uTexel.x,0.));
      float dy=field(center+vec2(0.,uTexel.y))-field(center-vec2(0.,uTexel.y));
      float t=uTime*.38;
      float rings=sin(length(p-vec2(sin(t*.35)*.25,cos(t*.27)*.2))*25.-t*2.+uScroll*.3);
      float crosswave=sin(length(p+vec2(.6,-.3))*18.+t*1.3);
      float energy=clamp(.29+rings*.17+crosswave*.09+abs(h)*2.7+length(vec2(dx,dy))*5.,0.,.999);
      float index=floor(energy*11.);
      float glyph=texture2D(uGlyphs,vec2((index+local.x)/11.,local.y)).r;
      float interaction=clamp(abs(h)*3.+length(vec2(dx,dy))*8.,0.,1.);
      vec3 ink=mix(vec3(.48,.72,.35),vec3(1.,.48,.19),interaction);
      float vignette=1.-smoothstep(.15,1.3,length(p)*.65);
      vec3 color=vec3(.018,.026,.020)+ink*glyph*(.23+energy*.55)*vignette;
      gl_FragColor=vec4(color,1.);
    }`;
  let glyphTexture;
  function createGlyphAtlas(){
    const atlas=document.createElement('canvas');atlas.width=11*16;atlas.height=24;
    const ctx=atlas.getContext('2d');ctx.fillStyle='#000';ctx.fillRect(0,0,atlas.width,atlas.height);
    ctx.fillStyle='#fff';ctx.font='11px Departure, monospace';ctx.textAlign='center';ctx.textBaseline='middle';
    [...' .,:;+=x+:.'].forEach((char,i)=>ctx.fillText(char,i*16+8,12));
    // Eleven atlas slots correspond to the eleven density symbols above.
    if(!glyphTexture)glyphTexture=gl.createTexture();
    gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,glyphTexture);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
    gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,atlas);
    gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);gl.activeTexture(gl.TEXTURE0);
  }
  function program(fragment) {
    function compile(type, source) {
      const shader = gl.createShader(type); gl.shaderSource(shader, source); gl.compileShader(shader);
      if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) { const info = gl.getShaderInfoLog(shader); gl.deleteShader(shader); throw new Error(info); }
      return shader;
    }
    const vs = compile(gl.VERTEX_SHADER, vertex), fs = compile(gl.FRAGMENT_SHADER, fragment);
    const p = gl.createProgram();gl.attachShader(p,vs);gl.attachShader(p,fs);gl.linkProgram(p);
    gl.deleteShader(vs);gl.deleteShader(fs);
    if (!gl.getProgramParameter(p,gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p));
    return { p, attr:gl.getAttribLocation(p,'aPosition'), uniforms:new Map() };
  }
  function uniform(p, name) {
    if (!p.uniforms.has(name)) p.uniforms.set(name,gl.getUniformLocation(p.p,name));
    return p.uniforms.get(name);
  }
  function use(p) {
    gl.useProgram(p.p); gl.bindBuffer(gl.ARRAY_BUFFER,quad);
    gl.enableVertexAttribArray(p.attr);gl.vertexAttribPointer(p.attr,2,gl.FLOAT,false,0,0);
  }
  function target(w,h) {
    const texture=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,texture);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,w,h,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
    const framebuffer=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,framebuffer);
    gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,texture,0);
    if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)throw new Error('Water framebuffer unavailable');
    gl.clearColor(128/255,0,128/255,0);gl.clear(gl.COLOR_BUFFER_BIT);
    return { texture,framebuffer };
  }
  function resize() {
    if(failed||lost)return;
    cssWidth=innerWidth;cssHeight=innerHeight;
    const dpr=Math.min(devicePixelRatio||1,1.25), scale=Math.min(1,1280/(cssWidth*dpr))*quality;
    canvas.width=Math.max(1,Math.floor(cssWidth*dpr*scale));canvas.height=Math.max(1,Math.floor(cssHeight*dpr*scale));
    const aspect=cssWidth/cssHeight;
    const w=aspect>=1?320:Math.max(96,Math.round(320*aspect));
    const h=aspect>=1?Math.max(96,Math.round(320/aspect)):320;
    if(size[0]!==w||size[1]!==h||targets.length!==2){
      targets.forEach(t=>{gl.deleteTexture(t.texture);gl.deleteFramebuffer(t.framebuffer);});
      size=[w,h];targets=[target(w,h),target(w,h)];front=0;
    }
    draw();
  }
  const dropData=new Float32Array(16);
  function step() {
    gl.bindFramebuffer(gl.FRAMEBUFFER,targets[1-front].framebuffer);gl.viewport(0,0,...size);use(simulation);
    gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,targets[front].texture);
    gl.uniform1i(uniform(simulation,'uState'),0);gl.uniform2f(uniform(simulation,'uTexel'),1/size[0],1/size[1]);
    gl.uniform1f(uniform(simulation,'uAspect'),cssWidth/cssHeight);
    dropData.fill(0);for(let i=0;i<4&&drops.length;i++)dropData.set(drops.shift(),i*4);
    gl.uniform4fv(uniform(simulation,'uDrops[0]'),dropData);gl.drawArrays(gl.TRIANGLE_STRIP,0,4);front=1-front;
  }
  function draw() {
    if(failed||lost||!targets.length)return;
    gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.viewport(0,0,canvas.width,canvas.height);use(display);
    gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,targets[front].texture);
    gl.uniform1i(uniform(display,'uState'),0);
    gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,glyphTexture);gl.uniform1i(uniform(display,'uGlyphs'),1);gl.activeTexture(gl.TEXTURE0);gl.uniform2f(uniform(display,'uTexel'),1/size[0],1/size[1]);
    gl.uniform2f(uniform(display,'uResolution'),cssWidth,cssHeight);gl.uniform1f(uniform(display,'uTime'),elapsed);
    gl.uniform1f(uniform(display,'uScroll'),scrollY/Math.max(1,innerHeight));gl.drawArrays(gl.TRIANGLE_STRIP,0,4);
  }
  function tick(now) {
    frame=0;if(paused||!visible||lost||failed)return;
    // Render at 30 fps; simulation time remains independent of screen refresh rate.
    if(now-lastRender<1000/30){frame=requestAnimationFrame(tick);return;}
    const raw=previous?(now-previous)/1000:1/30;
    const dt=Math.min(raw,.05);previous=now;lastRender=now;elapsed+=dt;accumulator+=dt;
    if(raw>.09){slowFrames++;}else slowFrames=Math.max(0,slowFrames-1);
    if(slowFrames>=5&&quality>.45){quality=Math.max(.45,quality*.75);slowFrames=0;resize();}
    let steps=0;while(accumulator>=1/60&&steps<3){step();accumulator-=1/60;steps++;}
    draw();frame=requestAnimationFrame(tick);
  }
  function start(){previous=0;if(!frame&&!paused&&visible&&!lost&&!failed)frame=requestAnimationFrame(tick);}
  function setPaused(value){paused=!!value;drops.length=0;if(paused){cancelAnimationFrame(frame);frame=0;}else start();}
  function fallback(error){failed=true;cancelAnimationFrame(frame);canvas.hidden=true;console.warn('Rapid water fallback:',error);}
  function init(){
    try{
      gl=canvas.getContext('webgl',{alpha:false,depth:false,stencil:false,antialias:false,powerPreference:'low-power'});
      if(!gl)throw new Error('WebGL is unavailable');
      failed=false;simulation=program(sim);display=program(render);quad=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,quad);
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,1,-1,-1,1,1,1]),gl.STATIC_DRAW);
      glyphTexture=null;createGlyphAtlas();
      document.fonts.load('11px Departure').then(()=>{if(!lost&&!failed){createGlyphAtlas();draw();}});
      targets=[];size=[1,1];resize();canvas.hidden=false;start();
    }catch(error){fallback(error);}
  }
  addEventListener('pointermove',e=>{
    if(paused||e.pointerType==='touch')return;
    const now=performance.now();if(now-lastPointer<24)return;lastPointer=now;
    if(drops.length<24)drops.push([e.clientX/cssWidth,1-e.clientY/cssHeight,.065,.00009]);
  },{passive:true});
  addEventListener('pointerdown',e=>{
    if(paused||e.target.closest('a,button,input,select,summary'))return;
    if(drops.length<24)drops.push([e.clientX/cssWidth,1-e.clientY/cssHeight,.48,.00032]);
  },{passive:true});
  let resizeFrame=0;
  addEventListener('resize',()=>{cancelAnimationFrame(resizeFrame);resizeFrame=requestAnimationFrame(resize);},{passive:true});
  document.addEventListener('visibilitychange',()=>{visible=!document.hidden;if(visible)start();else{cancelAnimationFrame(frame);frame=0;} });
  canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();lost=true;cancelAnimationFrame(frame);frame=0;canvas.hidden=true;});
  canvas.addEventListener('webglcontextrestored',()=>{lost=false;init();});
  window.RapidWater={setPaused};init();
})();
