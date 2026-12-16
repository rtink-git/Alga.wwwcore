import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import { fileURLToPath } from 'node:url';

const root = path.join(path.dirname(fileURLToPath(import.meta.url)), '../Alga.wwwcore');
const template = fs.readFileSync(path.join(root, 'Core/FileGenerators/AppJs/Builder.cs'), 'utf8');
const script = template.match(/var js = \$\$"""([\s\S]*?)""";/)[1]
  .replaceAll('{{background}}', JSON.stringify('#fff'))
  .replaceAll('{{workerScope}}', 'null')
  .replaceAll('{{workerUrl}}', JSON.stringify('/Moona/serviceworker.js'));
const compiled = new vm.Script(script);
const workerTemplate = fs.readFileSync(path.join(root, 'Core/FileGenerators/ServiceworkerJs/Builder.cs'), 'utf8');
const worker = workerTemplate.match(/const string code = """([\s\S]*?)""";/)[1];
new vm.Script(worker);

function run(param, telegram = true) {
  const redirects = [], registrations = [];
  const store = new Map();
  const location = {origin:'https://moona.example',protocol:'https:',hostname:'moona.example',
    pathname:'/uz/ru/',href:'https://moona.example/uz/ru/',replace:url=>redirects.push(url)};
  const navigator = {serviceWorker:{register:async (...args)=>registrations.push(args)}};
  const window = {location,navigator, matchMedia:()=>({matches:false}),addEventListener(){}};
  if (telegram) window.Telegram = {WebApp:{initData:'signed',initDataUnsafe:{start_param:param},
    ready(){},setBackgroundColor(){},setHeaderColor(){},expand(){}}};
  compiled.runInNewContext({
    window, navigator, document:{referrer:'',readyState:'complete'}, URL, TextDecoder, Uint8Array,
    atob, sessionStorage:{getItem:k=>store.get(k),setItem:(k,v)=>store.set(k,v)},
    console:{warn(){},error(){}}
  });
  return {redirects,registrations,window};
}
const encode = text=>Buffer.from(text).toString('base64url');
assert.deepEqual(run(encode('/uz/ru/p/платье?x=1')).redirects,['https://moona.example/uz/ru/p/%D0%BF%D0%BB%D0%B0%D1%82%D1%8C%D0%B5?x=1']);
for (const value of ['https://evil.example','javascript:alert(1)','//evil.example','/\\evil.example','/uz/ru/']) {
  assert.equal(run(encode(value)).redirects.length,0,value);
}
assert.equal(run('%%%').redirects.length,0);
assert.equal(run(encode('/p'), false).window.IS_RUNNING_IN_TELEGRAM_WEBAPP,false);
assert.equal(run(encode('/p')).registrations[0][0],'/Moona/serviceworker.js');
assert.equal(run(encode('/p')).window.IS_PWA_MODE,true);
console.log('PASS: AppJs and serviceworker template syntax; Telegram redirect, malformed base64, scoped registration and PWA flags.');
