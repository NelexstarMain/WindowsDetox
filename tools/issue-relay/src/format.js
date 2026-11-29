const FORBIDDEN_CHARACTERS = /[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F​-‏‪-‮⁦-⁩﻿]/g;

export function sanitizeTitle(text) {
  return text.replace(FORBIDDEN_CHARACTERS, '').replace(/\s+/g, ' ').trim();
}

export function sanitizeDescription(text) {
  return text.replace(/\r\n?/g, '\n').replace(FORBIDDEN_CHARACTERS, '').trim();
}

const WORD_JOINER = '\u2060';

function escapeLine(line) {
  return line
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/[\\`*_{}[\]()#+\-.!|~]/g, '\\$&')
    .replace(/#/g, `#${WORD_JOINER}`)
    .replace(/@/g, `@${WORD_JOINER}`)
    .replace(/:\/\//g, `:${WORD_JOINER}//`)
    .replace(/www/gi, (match) => `${match}${WORD_JOINER}`);
}

function quote(text) {
  return text.split('\n').map((line) => (line ? `> ${escapeLine(line)}  ` : '>'));
}

export function buildIssueBody({ description, appVersion, osVersion, imageUrls }) {
  const lines = [
    `**App version:** \`${appVersion}\``,
    `**Windows:** \`${osVersion}\``,
    '',
    '### Description',
    '',
    ...quote(description),
  ];

  if (imageUrls.length > 0) {
    lines.push('', '### Screenshots', '');
    imageUrls.forEach((url, index) => lines.push(`![Screenshot ${index + 1}](${url})`, ''));
  } else {
    lines.push('');
  }

  lines.push('---', '_Sent from the "Report a problem" form of the app._');
  return lines.join('\n');
}
