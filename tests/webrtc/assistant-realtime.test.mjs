import { test, afterEach } from "node:test";
import assert from "node:assert/strict";
import { connectAssistantVoice } from "../../docs/bot-assistant/examples/assistant-realtime.mjs";

const conversationId = "11111111-2222-3333-4444-555555555555";
const sdp = "v=0\r\nm=audio 9 UDP/TLS/RTP/SAVPF 111\r\n";
const settle = () => new Promise(resolve => setImmediate(resolve));
let connection;
afterEach(() => connection?.stop());

function environment(respond) {
  let peer;
  const calls = [], events = [], errors = [], answers = [];
  const track = { enabled: true, stopped: false, stop() { this.stopped = true; } };
  const stream = { getTracks: () => [track], getAudioTracks: () => [track] };
  const audio = { muted: false, srcObject: null, play: () => Promise.resolve(), pause() {} };
  class Peer {
    constructor() {
      peer = this;
      this.sent = [];
      this.channel = { readyState: "open", send: data => this.sent.push(JSON.parse(data)), close() { this.readyState = "closed"; } };
    }
    addTrack() {}
    createDataChannel() { return this.channel; }
    async createOffer() { return { sdp }; }
    async setLocalDescription() {}
    async setRemoteDescription(answer) { this.answer = answer; }
    close() { this.connectionState = "closed"; }
    emit(event) { this.channel.onmessage({ data: JSON.stringify(event) }); }
  }
  globalThis.RTCPeerConnection = Peer;
  Object.defineProperty(globalThis, "navigator", { configurable: true, value: { mediaDevices: { getUserMedia: async () => stream } } });
  globalThis.fetch = async (url, request) => {
    calls.push({ url, ...request, body: JSON.parse(request.body) });
    assert.equal(request.headers.Authorization, "Bearer fixture-jwt");
    if (url.endsWith("/realtime/sessions")) return { ok: true, json: async () => ({ success: true, data: { conversationId, sdp } }) };
    return respond ? respond(url, request) : { ok: true, json: async () => ({ success: true, data: { answer: "Approved answer.", sources: [] } }) };
  };
  return {
    calls, track, errors, answers, audio, get peer() { return peer; },
    async connect() {
      connection = await connectAssistantVoice({
        conversationId, audioElement: audio, getAccessToken: () => "fixture-jwt",
        onState: state => events.push(state), onError: error => errors.push(error), onAnswer: answer => answers.push(answer),
      });
      return connection;
    },
  };
}

function question(peer, id, message, overrides = {}) {
  peer.emit({ type: "input_audio_buffer.speech_started", item_id: id });
  peer.emit({ type: "input_audio_buffer.committed", item_id: id });
  peer.emit({ type: "response.created", response: { id, metadata: {} } });
  const done = { type: "response.done", response: { id, status: "completed", metadata: {}, output: [
    { type: "function_call", name: "ask_course_assistant", call_id: `call-${id}`, arguments: JSON.stringify({ message }), ...overrides },
  ] } };
  peer.emit(done);
  return done;
}

test("voice answers use the authorized course API and duplicate or old tool events are ignored", async () => {
  const f = environment();
  await f.connect();
  const done = question(f.peer, "current", "Explain this");
  f.peer.emit(done);
  await settle();
  assert.equal(f.calls.length, 2);
  assert.deepEqual(f.calls[1].body, { message: "Explain this", searchMode: "course_only", stream: false });
  const response = f.peer.sent.find(e => e.type === "response.create").response;
  assert.equal(response.conversation, "none");
  assert.equal(JSON.parse(response.input[0].content[0].text).approved_answer, "Approved answer.");
  assert.equal(f.answers.length, 1);
});

test("barge-in suppresses late answers and serializes the next question", async () => {
  let release;
  const f = environment(() => new Promise(resolve => { release = resolve; }));
  await f.connect();
  question(f.peer, "one", "First question");
  await settle();
  question(f.peer, "two", "Second question");
  assert.equal(f.audio.muted, true);
  assert.equal(f.calls.length, 2);
  release({ ok: true, json: async () => ({ success: true, data: { answer: "Old answer" } }) });
  await settle();
  assert.equal(f.calls.length, 3);
  assert.equal(f.calls[2].body.message, "Second question");
  assert.equal(f.peer.sent.filter(e => e.type === "response.create").length, 0);
  release({ ok: true, json: async () => ({ success: true, data: { answer: "Current answer" } }) });
  await settle();
  assert.equal(f.answers[0].answer, "Current answer");
});

test("revoked access stops microphone and never speaks an unverified answer", async () => {
  const f = environment(() => ({ ok: false, status: 403 }));
  await f.connect();
  question(f.peer, "one", "Question");
  await settle();
  assert.equal(f.track.stopped, true);
  assert.equal(f.errors[0].status, 403);
  assert.equal(f.peer.sent.filter(e => e.type === "response.create").length, 0);
});

test("stop releases media and late response events cannot restart playback", async () => {
  const f = environment();
  const voice = await f.connect();
  voice.setMuted(true);
  assert.equal(f.track.enabled, false);
  voice.stop();
  f.peer.emit({ type: "response.created", response: { id: "late", metadata: { turn: "1" } } });
  assert.equal(f.track.stopped, true);
  assert.equal(f.audio.srcObject, null);
});

test("a failed SDP exchange releases microphone tracks", async () => {
  const f = environment();
  globalThis.fetch = async () => ({ ok: false, status: 503 });
  await assert.rejects(f.connect(), /503/);
  assert.equal(f.track.stopped, true);
});

test("model-selected scope and unknown tools never reach the backend", async () => {
  for (const overrides of [
    { arguments: JSON.stringify({ message: "Question", courseId: "foreign" }) },
    { name: "arbitrary_search" },
  ]) {
    const f = environment();
    await f.connect();
    question(f.peer, "one", "Question", overrides);
    await settle();
    assert.equal(f.calls.length, 1);
    assert.equal(f.track.stopped, true);
    assert.equal(f.errors.length, 1);
  }
});
