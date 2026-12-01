using System;
using System.Web.Script.Serialization;

namespace Lunaria
{
    internal static class ChatGptBrowserPage
    {
        // Every operation runs in the top document only. Recheck the path inside the
        // script as a navigation may finish after the host checked CoreWebView2.Source.
        internal static string Script(string canonical, string operation, string input)
        {
            var json = new JavaScriptSerializer();
            return "(function(path,op,text){" + Body + "})(" +
                json.Serialize(new Uri(canonical).AbsolutePath) + "," +
                json.Serialize(operation) + "," + json.Serialize(input ?? "") + ")";
        }

        const string Body = @"
if (window !== window.top || location.origin !== 'https://chatgpt.com' ||
    location.pathname.replace(/\/$/, '') !== path) return {state:'elsewhere'};
const main = document.querySelector('main');
if (!main) return {state:'loading'};
const shown = n => n && n.isConnected && n.getClientRects().length && getComputedStyle(n).visibility !== 'hidden';
const plain = v => (v || '').replace(/\r\n?/g,'\n').replace(/\u00a0/g,' ').trim();
const rows = Array.from(main.querySelectorAll('[data-message-author-role]')).filter(n =>
    /^(user|assistant)$/.test(n.dataset.messageAuthorRole) && shown(n));
const composer = Array.from(document.querySelectorAll('#prompt-textarea')).find(n =>
    shown(n) && (n.isContentEditable || n instanceof HTMLTextAreaElement));
const stop = Array.from(document.querySelectorAll('button[data-testid=stop-button]')).some(shown);
const form = composer && (composer.closest('form') || composer.closest('[data-type=unified-composer]') ||
    composer.closest('[id=thread-bottom-container]') || composer.parentElement.parentElement.parentElement);
const area = form || main;
const send = Array.from(area.querySelectorAll('button[data-testid=send-button],button#composer-submit-button')).find(n=>
    shown(n) && (n.getAttribute('data-testid')==='send-button' ||
    /^(send (prompt|message)|发送(消息|提示)(词)?)$/i.test(n.getAttribute('aria-label')||'')));
function content(n){
    const role=n.dataset.messageAuthorRole;
    let blocks=Array.from(n.querySelectorAll(role==='assistant'?'.markdown':'.whitespace-pre-wrap'));
    blocks=blocks.filter(x=>shown(x) && !blocks.some(p=>p!==x && p.contains(x)));
    if(!blocks.length) blocks=[n];
    return plain(blocks.map(x=>x.innerText || '').join('\n\n')).slice(0,24000);
}
if (op==='read'){
    const messages=[];
    rows.slice(-64).forEach((n,i)=>{
        const body=content(n);
        if(!body)return;
        const turn=n.closest('[data-testid^=conversation-turn-]');
        const id=n.dataset.messageId || (turn && turn.dataset.testid) || ('visible-'+(rows.length-Math.min(64,rows.length)+i));
        messages.push({Id:id,Role:n.dataset.messageAuthorRole,Text:body});
    });
    return {state:messages.length ? (composer?'ready':'readonly') : 'loading',busy:stop,lines:messages};
}
if (!rows.length || !composer || !form) return {state:'unavailable'};
if (stop) return {state:'busy'};
const draft=()=>plain(composer instanceof HTMLTextAreaElement?composer.value:composer.innerText);
if (form.querySelector('input[type=file]') && Array.from(form.querySelectorAll('input[type=file]')).some(f=>f.files && f.files.length))
    return {state:'attachment'};
if (Array.from(form.querySelectorAll('[data-testid^=""attachment-thumbnail""],[data-testid*=""remove-file""],button[aria-label*=""Remove file""],button[aria-label*=""移除文件""]')).some(shown))
    return {state:'attachment'};
if (op==='prepare'){
    if (draft())return {state:'draft'};
    composer.focus();
    if(composer instanceof HTMLTextAreaElement){
        Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(composer,text);
        composer.dispatchEvent(new Event('input',{bubbles:true}));
    } else if (!document.execCommand('insertText',false,text)) return {state:'unsupported'};
    return {state:draft()===plain(text)?'prepared':'changed'};
}
if(op==='click'){
    if(draft()!==plain(text))return {state:'changed'};
    if(!send || send.disabled || send.getAttribute('aria-disabled')==='true')return {state:'noButton'};
    send.click();
    return {state:'clicked'};
}
return {state:'unsupported'};
";
    }
}
