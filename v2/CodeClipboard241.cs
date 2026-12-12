using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace Phainon
{
    internal static class CodeClipboard241
    {
        internal sealed record BatchResult(int Copied,int Requested,bool HistoryEnabled);
        private static bool Write(string value,bool flush)
        {
            var data=new DataPackage{RequestedOperation=DataPackageOperation.Copy};data.SetText(value);
            bool copied=Clipboard.SetContentWithOptions(data,new ClipboardContentOptions{IsAllowedInHistory=true,IsRoamable=false});if(copied&&flush)Clipboard.Flush();return copied;
        }
        internal static bool Copy(string value)=>Write(value,true);
        private static async Task<bool> InHistory(string value)
        {
            try
            {
                var history=await Clipboard.GetHistoryItemsAsync();
                if(history.Status!=ClipboardHistoryItemsResultStatus.Success)return false;
                foreach(var item in history.Items.Where(i=>i.Content.Contains(StandardDataFormats.Text)))
                    if(string.Equals(await item.Content.GetTextAsync(),value,StringComparison.OrdinalIgnoreCase))return true;
            }
            catch(COMException) { /* Clipboard may briefly be owned by another process. */ }
            return false;
        }
        internal static async Task<BatchResult> CopyBatch(string[] values,CancellationToken token)
        {
            values=values.Where(value=>!string.IsNullOrWhiteSpace(value)).Select(value=>value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(25).ToArray();
            if(!Clipboard.IsHistoryEnabled())return new(0,values.Length,false);
            int copied=0;
            foreach(string code in values)
            {
                token.ThrowIfCancellationRequested();
                // Reusing an existing entry avoids duplicating codes when a batch is clicked again.
                if(await InHistory(code)){copied++;continue;}
                bool written=false;
                for(int attempt=0;attempt<3&&!written;attempt++)
                {
                    token.ThrowIfCancellationRequested();
                    // Flush raises a second clipboard update on some Windows builds. History
                    // owns each batch entry; no Flush is needed while the app remains running.
                    try {written=Write(code,false);}catch(COMException) { }
                    if(!written)await Task.Delay(200,token);
                }
                if(!written)break;
                bool confirmed=false;
                // History persistence is asynchronous. Observe the successful write without
                // rewriting it, and never advance to the next code until this one is present.
                for(int poll=0;poll<25&&!confirmed;poll++)
                {await Task.Delay(200,token);confirmed=await InHistory(code);}
                if(!confirmed)break;copied++;
            }
            return new(copied,values.Length,true);
        }
    }
}
