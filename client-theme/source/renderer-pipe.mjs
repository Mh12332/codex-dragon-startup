import { spawn } from 'node:child_process';
import { StringDecoder } from 'node:string_decoder';

// Chromium uses two inherited streams for JSON messages. No socket is opened.
export class RendererPipe {
  #pending = new Map();
  #buffer = '';
  #sequence = 0;
  #failure;

  constructor(executable, args) {
    this.child = spawn(executable, [...args, '--remote-debugging-pipe'], {
      stdio: ['ignore', 'ignore', 'ignore', 'pipe', 'pipe'],
      windowsHide: true,
    });
    this.input = this.child.stdio[3];
    this.output = this.child.stdio[4];
    const decoder = new StringDecoder('utf8');
    this.output.on('data', (data) => this.#receive(decoder.write(data)));
    this.child.once('error', (error) => this.#close(error));
    this.child.once('exit', () => this.#close(new Error('渲染进程已退出')));
    this.input.on('error', (error) => this.#close(error));
    this.output.on('error', (error) => this.#close(error));
    this.output.once('end', () => this.#close(new Error('渲染连接已关闭')));
  }

  call(method, params = {}, sessionId) {
    if (this.#failure) return Promise.reject(this.#failure);
    const id = ++this.#sequence;
    const message = JSON.stringify({ id, method, params, sessionId });
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.#pending.delete(id);
        reject(new Error(`${method} 响应超时`));
      }, 7000);
      this.#pending.set(id, { resolve, reject, timer });
      this.input.write(`${message}\0`);
    });
  }

  #receive(text) {
    this.#buffer += text;
    let end;
    while ((end = this.#buffer.indexOf('\0')) !== -1) {
      const frame = this.#buffer.slice(0, end);
      this.#buffer = this.#buffer.slice(end + 1);
      let response;
      try { response = JSON.parse(frame); } catch { continue; }
      const pending = this.#pending.get(response.id);
      if (!pending) continue;
      this.#pending.delete(response.id);
      clearTimeout(pending.timer);
      if (response.error) pending.reject(new Error(response.error.message));
      else pending.resolve(response.result);
    }
  }

  #close(error) {
    if (this.#failure) return;
    this.#failure = error;
    for (const pending of this.#pending.values()) {
      clearTimeout(pending.timer);
      pending.reject(error);
    }
    this.#pending.clear();
  }
}
