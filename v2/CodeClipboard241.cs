using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace Phainon
{
    internal static class CodeClipboard241
    {
        internal sealed record BatchResult(int Copied,int Requested,bool HistoryEnabled);
        internal static bool Copy(string value)
        {
            var data=new DataPackage{RequestedOperation=DataPackageOperation.Copy};data.SetText(value);
            bool copied=Clipboard.SetContentWithOptions(data,new ClipboardContentOptions{IsAllowedInHistory=true,IsRoamable=false});if(copied)Clipboard.Flush();return copied;
        }
        internal static async Task<BatchResult> CopyBatch(string[] values,CancellationToken token)
        {
            values=values.Distinct(StringComparer.OrdinalIgnoreCase).Take(25).ToArray();
            if(!Clipboard.IsHistoryEnabled())return new(0,values.Length,false);
            int copied=0;
            foreach(string code in values)
            {
                bool confirmed=false;
                for(int attempt=0;attempt<3&&!confirmed;attempt++)
                {
                    token.ThrowIfCancellationRequested();if(!Copy(code)){await Task.Delay(160,token);continue;}
                    await Task.Delay(200,token);
                    var history=await Clipboard.GetHistoryItemsAsync();
                    if(history.Status!=ClipboardHistoryItemsResultStatus.Success)continue;
                    foreach(var item in history.Items.Where(i=>i.Content.Contains(StandardDataFormats.Text)))
                    {
                        string text=await item.Content.GetTextAsync();if(text==code){confirmed=true;break;}
                    }
                }
                if(!confirmed)break;copied++;
            }
            return new(copied,values.Length,true);
        }
    }
}
