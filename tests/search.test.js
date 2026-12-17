const test = require('node:test');
const assert = require('node:assert/strict');
const destination = require('../ui/search');
test('URLs, Unicode, local servers and ports', () => {
  assert.equal(destination('  Example.org/path?q=1 '), 'https://example.org/path?q=1');
  assert.equal(destination('ПРИМЕР.рф'), 'https://xn--e1afmkfd.xn--p1ai/');
  assert.equal(destination('localhost:8080/a'), 'http://localhost:8080/a');
  assert.equal(destination('127.0.0.1:321'), 'http://127.0.0.1:321/');
  assert.equal(destination('http://a.test/p q'), 'http://a.test/p%20q');
  assert.equal(destination('  '), '');
});
test('Google by default, DuckDuckGo by choice', () => {
  const query = 'привет + & #';
  assert.equal(destination(query), 'https://www.google.com/search?q=' + encodeURIComponent(query));
  assert.equal(destination(query,'duck'), 'https://duckduckgo.com/?q=' + encodeURIComponent(query));
  assert.equal(destination('a.b c', 'unknown'), 'https://www.google.com/search?q=a.b%20c');
});
test('Only HTTP and HTTPS navigate directly', () => {
  for (const q of ['javascript:alert(1)', 'file:///C:/test', 'data:text/html,hi','https://bad host']) {
    assert.equal(destination(q), 'https://www.google.com/search?q=' + encodeURIComponent(q));
  }
});
