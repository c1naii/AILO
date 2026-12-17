'use strict';

function destination(input, engine) {
  const value = input.trim();
  if (!value) return '';
  const explicit = /^https?:\/\//i.test(value);
  const local = /^(localhost|\d{1,3}(?:\.\d{1,3}){3}|\[[\da-f:]+\])(?=[:/?#]|$)/i.test(value);
  const domain = /^[^\s/:@?#]+\.[^\s/:@?#]+(?=[:/?#]|$)/u.test(value);
  if (explicit || local || domain) {
    try {
      const url = new URL(explicit ? value : (local ? 'http://' : 'https://') + value);
      if (!url.username && !url.password && !url.hostname.includes('..')) return url.href;
    } catch { /* Invalid addresses are treated as search terms. */ }
  }
  return searchUrl(value,engine);
}

function eligibleQuery(value) {
  return value.length >= 2 && value.length <= 100 && !/[.:@\/\\?#]/.test(value);
}

function searchUrl(value, engine) {
  const base = engine === 'duck' ? 'https://duckduckgo.com/?q=' : 'https://www.google.com/search?q=';
  return base + encodeURIComponent(value);
}

if (typeof module !== 'undefined') module.exports = destination;
