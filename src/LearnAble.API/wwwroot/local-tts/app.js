const $ = id => document.getElementById(id);
let token = '', refreshToken = '', user, options, pages = [], active = '', material = '', dirty = false, polling = false, pollCursor = 0;
const jobs = new Map();
let pairingTimer;
function clearPairing() {
  clearTimeout(pairingTimer);
  $('pair-token').value=''; $('pair-agent-id').value=''; $('pair-expiry').value='';
  $('pairing-details').hidden=true;
}
const labels = {PENDING:'Đang chờ agent',GENERATING:'Đang tạo',PROCESSING:'Đang tạo',UPLOADING:'Đang tải audio',READY_FOR_REVIEW:'Sẵn sàng duyệt',APPROVED:'Đã duyệt',FAILED:'Thất bại',CANCELLED:'Đã hủy',COMPLETED:'Hoàn tất'};
function message(text) { $('message').textContent = text; }
function element(tag, text) { const node = document.createElement(tag); if (text !== undefined) node.textContent = text; return node; }
async function api(path, method = 'GET', body, form = false) {
  const response = await fetch('/api/v1' + path, {method, headers:{...(token ? {Authorization:'Bearer '+token}:{}),...(!form && body !== undefined ? {'Content-Type':'application/json'}:{})},body:body === undefined ? undefined : form ? body : JSON.stringify(body),cache:'no-store'});
  const result = await response.json();
  if (!response.ok || !result.success) {
    if (response.status === 401 && token) { logout(); }
    throw new Error(result.message || 'Không thể thực hiện thao tác.');
  }
  return result.data;
}
async function action(button, fn) {
  button.disabled = true;
  try { await fn(); } catch(error) { message(error.message); } finally { button.disabled = false; }
}
function logout() {
  clearPairing();
  const oldRefresh = refreshToken;
  token = ''; refreshToken = ''; jobs.clear(); pages=[]; dirty=false; user=undefined;
  $('workspace').hidden=true; $('login-panel').hidden=false; $('player').pause(); $('player').removeAttribute('src');
  if (oldRefresh) api('/auth/logout','POST',{refreshToken:oldRefresh}).catch(()=>{});
}
$('login').addEventListener('submit', event => { event.preventDefault(); action(event.submitter, async()=>{
  if (location.protocol !== 'https:' && !['localhost','127.0.0.1'].includes(location.hostname)) throw new Error('Hãy mở trang bằng HTTPS trước khi đăng nhập.');
  const fields = new FormData(event.target);
  const result = await api('/auth/login','POST',{identifier:fields.get('identifier'),password:fields.get('password')});
  if (result.role !== 'Lecturer' || result.mustChangePassword) throw new Error('Cần tài khoản giảng viên đã đổi mật khẩu theo yêu cầu.');
  token=result.accessToken; refreshToken=result.refreshToken; event.target.reset();
  user=await api('/auth/me'); options=await api('/lecturer/tts-options');
  $('account').textContent=user.fullName; $('login-panel').hidden=true; $('workspace').hidden=false;
  $('voice').replaceChildren(new Option(options.voiceId,options.voiceId));
  await loadMaterials(); await loadTopics(); await devices(); message('Đã đăng nhập.');
}); });
$('logout').onclick=()=>{logout();message('Đã đăng xuất.');};
$('register-device').onsubmit=event=>{event.preventDefault();action(event.submitter,async()=>{
  if(location.protocol!=='https:')throw new Error('Kết nối thiết bị yêu cầu HTTPS.');
  clearPairing();
  const fields=new FormData(event.target);
  const device=await api('/tts-agents/register','POST',{deviceName:fields.get('deviceName'),agentVersion:'0.2.0',modelVersion:options.modelVersion,capabilities:'{}'});
  $('pair-agent-id').value=device.agentId; $('pair-expiry').value=device.expiresAt; $('pair-token').value=device.token;
  $('pairing-details').hidden=false; pairingTimer=setTimeout(clearPairing,120000);
  await devices(); message('Đăng ký thành công. Nhập thông tin này vào Pair Device trên máy của bạn.');
});};
$('copy-device-token').onclick=event=>action(event.target,async()=>{
  if(!$('pair-token').value)throw new Error('Token đã được xóa. Thu hồi registration cũ trước khi tạo mới.');
  await navigator.clipboard.writeText($('pair-token').value);
  $('pair-token').value=''; message('Đã sao chép. Dán ngay vào ứng dụng và xóa clipboard sau khi kết nối.');
});
$('clear-device-token').onclick=clearPairing;
async function loadMaterials() {
  const selected=$('materials').value;
  const result=await api('/learningmaterials?uploadedBy='+encodeURIComponent(user.userId)+'&pageSize=100');
  $('materials').replaceChildren(new Option('Chọn tài liệu',''),...result.items.filter(m=>m.materialType==='PDF').map(m=>new Option(m.title,m.materialId)));
  $('materials').value=selected;
}
async function loadTopics() {
  const result=await api('/topics?pageSize=100');
  $('topics').replaceChildren(new Option('Chọn chủ đề',''),...result.items.map(t=>new Option(t.topicName,t.topicId)));
}
$('refresh-materials').onclick=e=>action(e.target,loadMaterials);
$('upload').onsubmit=event=>{event.preventDefault();action(event.submitter,async()=>{
  const form=new FormData(event.target); const file=form.get('file');
  if (!file.name.toLowerCase().endsWith('.pdf') || file.size>20*1024*1024) throw new Error('Chọn PDF tối đa 20 MB.');
  const created=await api('/learningmaterials','POST',form,true); await loadMaterials(); $('materials').value=created.materialId;
  event.target.reset(); dirty=false; await loadPages(); message('Đã tải PDF và tách trang.');
});};
async function devices() {
  const list=await api('/lecturer/tts-agents'); const now=Date.now();
  const online=list.some(d=>!d.revokedAt && Date.parse(d.expiresAt)>now && now-Date.parse(d.lastSeenAt)<90000 && d.modelVersion===options.modelVersion);
  $('device-status').textContent=online?'Agent đang kết nối.':'Chưa có agent phù hợp đang online. Job vẫn được xếp hàng và sẽ chạy khi máy kết nối lại.';
  const holder=$('devices'); holder.replaceChildren();
  for (const device of list.filter(d=>!d.revokedAt && Date.parse(d.expiresAt)>now)) {
    const row=element('div'); row.append(element('span',`${device.deviceName} · ${device.modelVersion} `));
    const revoke=element('button','Ngắt kết nối máy'); revoke.type='button'; revoke.onclick=()=>action(revoke,async()=>{await api('/lecturer/tts-agents/'+device.agentId,'DELETE');await devices();});row.append(revoke);holder.append(row);
  }
}
async function loadPages(keep=false) {
  if (!$('materials').value) { $('editor').hidden=true; return; }
  const materialId=$('materials').value;
  const result=await api('/lecturer/materials/'+materialId+'/slides');
  if (materialId!==$('materials').value) return;
  material=materialId; pages=result; const previous=active; active=keep && pages.some(p=>p.slideId===previous)?previous:pages[0]?.slideId;
  $('page-select').replaceChildren(...pages.map(p=>new Option('Trang '+p.slideNumber,p.slideId)));
  $('page-select').value=active; $('editor').hidden=!active; render(keep);
}
$('materials').onchange=()=>{if(dirty&&!confirm('Bỏ thay đổi lời đọc chưa lưu?')){$('materials').value=material;return;}dirty=false;action($('materials'),()=>loadPages());};
$('page-select').onchange=()=>{if(dirty&&!confirm('Bỏ thay đổi lời đọc chưa lưu?')){$('page-select').value=active;return;}active=$('page-select').value;dirty=false;render();};
$('narration').oninput=()=>{dirty=true;$('unsaved').textContent='Lời đọc chưa được lưu.';};
function render(keep=false) {
  const page=pages.find(p=>p.slideId===active); if(!page)return;
  $('original').value=page.originalText;
  if(!keep||!dirty){$('narration').value=page.ttsText;dirty=false;$('unsaved').textContent='';}
  $('extraction').textContent=page.extractionStatus==='EXTRACTED'?'Đã trích xuất văn bản. Hãy kiểm tra lời đọc trước khi tạo.':'Trang thiếu văn bản. Nhập lời đọc cho hình, biểu đồ hoặc công thức trước khi tạo audio.';
  $('versions').replaceChildren();
  for(const audio of page.audioVersions){
    const row=element('article');row.className='version';
    const published=page.publishedAudioId===audio.audioId;
    row.append(element('p',`Phiên bản ${audio.version} · ${published?'Đang phát cho sinh viên':labels[audio.status]||audio.status}${audio.durationSeconds?' · '+audio.durationSeconds.toFixed(1)+' giây':''}`));
    const details=element('details');details.append(element('summary','Xem lời đọc phiên bản này'),element('pre',audio.textSnapshot));row.append(details);
    if(['READY_FOR_REVIEW','APPROVED'].includes(audio.status)){
      const preview=element('button','Nghe phiên bản '+audio.version);preview.type='button';preview.onclick=()=>action(preview,async()=>{
        const link=await api(`/lecturer/slides/${page.slideId}/audio/${audio.audioId}/playback-url`);
        $('player').src=link.url;$('player').load();$('player').focus();message('Đã tải phiên bản '+audio.version+'. Nhấn phát để nghe.');
      });row.append(preview);
      if(!published){const approve=element('button','Duyệt và chọn phát');approve.type='button';approve.onclick=()=>action(approve,async()=>{
        if(!confirm('Chọn phiên bản '+audio.version+' làm audio cho sinh viên?'))return;
        await api(`/lecturer/slides/${page.slideId}/audio/${audio.audioId}/approve`,'POST');await loadPages(true);message('Đã duyệt phiên bản '+audio.version+'.');
      });row.append(approve);}
    }
    $('versions').append(row);
  }
}
async function save(){await api('/lecturer/slides/'+active+'/tts-text','PATCH',{text:$('narration').value});dirty=false;$('unsaved').textContent='Đã lưu lời đọc.';}
$('save').onclick=e=>action(e.target,async()=>{await save();message('Đã lưu lời đọc.');});
$('generate').onclick=e=>action(e.target,async()=>{
  await save(); const job=await api('/lecturer/slides/'+active+'/audio/generate','POST',{voiceId:options.voiceId,speed:1,idempotencyKey:crypto.randomUUID()});
  jobs.set(job.jobId,job);await loadPages(true);message('Đã xếp hàng. Audio đang công bố được giữ đến khi bạn duyệt bản mới.');
});
$('generate-all').onclick=e=>action(e.target,async()=>{
  if(dirty)await save();const batch=await api('/lecturer/materials/'+$('materials').value+'/audio/generate','POST',{voiceId:options.voiceId,speed:1,idempotencyKey:crypto.randomUUID()});
  batch.jobs.forEach(job=>jobs.set(job.jobId,job));await loadPages(true);message('Đã xếp hàng '+batch.jobs.length+' trang có lời đọc.');
});
$('publish-material').onclick=e=>action(e.target,async()=>{
  if(!confirm('Công bố tài liệu để sinh viên truy cập? Chỉ audio đã duyệt được phát.'))return;
  await api('/learningmaterials/'+$('materials').value+'/publish','PATCH');message('Đã công bố tài liệu.');
});
$('playback-speed').onchange=()=>{$('player').playbackRate=Number($('playback-speed').value);};
setInterval(async()=>{
  if(!token||polling||document.hidden)return;polling=true;
  try{
    await devices();let changed=false,done=0,failed=0;
    const pending=[...jobs.values()].filter(job=>!['COMPLETED','FAILED','CANCELLED'].includes(job.status));
    for(const batchId of [...new Set(pending.filter(job=>job.batchId).map(job=>job.batchId))].slice(0,3)){
      const batch=await api('/lecturer/tts-batches/'+batchId);
      for(const latest of batch.jobs){changed ||= jobs.get(latest.jobId)?.status!==latest.status;jobs.set(latest.jobId,latest);}
    }
    const singles=pending.filter(job=>!job.batchId);
    for(let i=0;i<Math.min(singles.length,3);i++){
      const job=singles[(pollCursor+i)%singles.length];const latest=await api('/lecturer/tts-jobs/'+job.jobId);
      changed ||= latest.status!==job.status;jobs.set(job.jobId,latest);
    }
    pollCursor+=3;
    for(const job of jobs.values()){if(job.status==='COMPLETED')done++;if(['FAILED','CANCELLED'].includes(job.status))failed++;}
    if(jobs.size)$('batch-status').textContent=`Hoàn tất ${done}/${jobs.size}; lỗi hoặc hủy ${failed}. Chọn tạo phiên bản mới để thử lại trang lỗi.`;
    if(changed){await loadPages(true);message('Trạng thái tạo audio vừa được cập nhật.');}
  }catch(error){message(error.message);}finally{polling=false;}
},5000);
window.addEventListener('beforeunload',event=>{if(dirty){event.preventDefault();event.returnValue='';}});
