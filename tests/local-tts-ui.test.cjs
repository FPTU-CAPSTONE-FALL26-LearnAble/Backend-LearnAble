const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { createRequire } = require('node:module');
const requireFrontend = createRequire(path.resolve('../../frontend/Web-Frontend-LearnAble/package.json'));
const { JSDOM } = requireFrontend('jsdom');

test('lecturer UI saves before queuing, preserves edits during polling and requires approval confirmation', async () => {
  const base = 'src/LearnAble.API/wwwroot/local-tts/';
  const dom = new JSDOM(fs.readFileSync(base+'index.html','utf8'), { url:'https://learnable.test/local-tts/index.html', runScripts:'outside-only', pretendToBeVisual:true });
  const w = dom.window, d = w.document, calls=[];
  let poll, completed=false, published=false, saved='Saved narration';
  w.setInterval = cb => { poll=cb; return 1; };
  w.confirm = () => true;
  w.HTMLMediaElement.prototype.pause = () => {};
  w.HTMLMediaElement.prototype.load = () => {};
  const page = () => ({slideId:'page',slideNumber:1,originalText:'<img src=x onerror=alert(1)>',ttsText:saved,extractionStatus:'EXTRACTED',
    publishedAudioId:published?'audio':null,audioVersions:completed?[{audioId:'audio',version:1,status:'READY_FOR_REVIEW',textSnapshot:'Edited narration',durationSeconds:2}]:[]});
  w.fetch = async (url, init={}) => {
    const route=url.replace('/api/v1',''), body=init.body?JSON.parse(init.body):undefined;
    calls.push({route,method:init.method,body});
    let data;
    if(route==='/auth/login') data={role:'Lecturer',accessToken:'test-only',refreshToken:'test-only'};
    else if(route==='/auth/me') data={userId:'lecturer',fullName:'Lecturer'};
    else if(route==='/lecturer/tts-options') data={voiceId:'learnable_vi',modelVersion:'v1'};
    else if(route.startsWith('/learningmaterials?')) data={items:[{materialId:'material',title:'Course PDF',materialType:'PDF'}]};
    else if(route.startsWith('/topics?')) data={items:[{topicId:'topic',topicName:'Topic'}]};
    else if(route==='/lecturer/tts-agents') data=[];
    else if(route==='/lecturer/materials/material/slides') data=[page()];
    else if(route==='/lecturer/slides/page/tts-text') { saved=body.text; data=null; }
    else if(route==='/lecturer/slides/page/audio/generate') data={jobId:'job',status:'PENDING'};
    else if(route==='/lecturer/tts-jobs/job') data={jobId:'job',status:completed?'COMPLETED':'PENDING'};
    else if(route==='/lecturer/slides/page/audio/audio/approve') { published=true; data=null; }
    else throw new Error('Unexpected route '+route);
    return {ok:true,status:200,json:async()=>({success:true,data})};
  };
  w.eval(fs.readFileSync(base+'app.js','utf8'));
  const wait=async(predicate)=>{for(let i=0;i<80;i++){if(predicate())return;await new Promise(r=>setTimeout(r,5));}assert.fail('UI did not settle: '+d.getElementById('message').textContent);};
  d.querySelector('[name=identifier]').value='lecturer'; d.querySelector('[name=password]').value='test-only';
  d.getElementById('login').dispatchEvent(new w.SubmitEvent('submit',{cancelable:true,submitter:d.querySelector('#login button')}));
  await wait(()=>d.getElementById('materials').options.length===2);
  d.getElementById('materials').value='material'; d.getElementById('materials').dispatchEvent(new w.Event('change'));
  await wait(()=>!d.getElementById('editor').hidden);
  assert.equal(d.getElementById('original').value,'<img src=x onerror=alert(1)>'); assert.equal(d.querySelectorAll('img').length,0);
  d.getElementById('narration').value='Edited narration';d.getElementById('narration').dispatchEvent(new w.Event('input'));
  d.getElementById('generate').click();
  await wait(()=>calls.some(c=>c.route.endsWith('/audio/generate'))&&!d.getElementById('generate').disabled);
  const saveIndex=calls.findIndex(c=>c.route.endsWith('/tts-text')), generateIndex=calls.findIndex(c=>c.route.endsWith('/audio/generate'));
  assert.ok(saveIndex<generateIndex);assert.equal(calls[saveIndex].body.text,'Edited narration');
  d.getElementById('narration').value='Unfinished edit';d.getElementById('narration').dispatchEvent(new w.Event('input'));
  completed=true;await poll();
  assert.equal(d.getElementById('narration').value,'Unfinished edit');
  const approve=[...d.querySelectorAll('#versions button')].find(b=>b.textContent==='Duyệt và chọn phát');assert.ok(approve, d.getElementById('versions').textContent+'; '+d.getElementById('message').textContent+'; '+calls.map(c=>c.route).join(','));
  w.confirm=()=>false;approve.click();await wait(()=>!approve.disabled);assert.equal(published,false);
  w.confirm=()=>true;approve.click();await wait(()=>published&&!approve.disabled);assert.equal(published,true);
  dom.window.close();
});
