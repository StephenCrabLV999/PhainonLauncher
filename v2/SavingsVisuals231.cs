using System;
using System.IO;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Phainon
{
    internal static class SavingsVisuals231
    {
        internal static readonly string[] Colors={"74B5ED","B29BE0","7ACFA8","F1C978","DB9BB4","EBA06A"};
        internal static Image Resource(Game game,string kind,double size=28)=>new Image {Source=Ui.Image(System.IO.Path.Combine(AppContext.BaseDirectory,"Assets","Resources231",(game.IsRail?"hsr":"gi")+"-"+kind+".png")),Width=size,Height=size,Stretch=Stretch.Uniform};
        internal static string Details241(Game game,PullSavings231.Profile p,PullSavings231.Result r,int i)
        {
            var items=r.Items.Where(x=>x.Category==PullSavings231.Categories[i]).ToArray();decimal total=r.Slices.Sum();
            string text=L10n.T(PullSavings231.Categories[i])+" · "+(total>0?r.Slices[i]/total:0).ToString("P1")+"\n"+items.Sum(x=>x.Currency).ToString("N0")+" "+L10n.T(PullSavings231.Currency(game))+" · "+items.Sum(x=>x.Tickets).ToString("N0")+" "+L10n.T(PullSavings231.Ticket(game))+"\n"+r.Slices[i].ToString("N2")+" "+L10n.T("抽");
            long premium=items.Sum(x=>x.Premium);if(premium>0)text+="\n"+premium.ToString("N0")+" "+L10n.T(PullSavings231.Premium(game))+" · "+L10n.T(p.IncludePremium?"已计入":"未计入");return text;
        }
        internal static FrameworkElement Pie(Game game,PullSavings231.Profile profile,PullSavings231.Result result,Action<int> inspect)
        {
            var grid=new Grid {ColumnSpacing=18};grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(220)});grid.ColumnDefinitions.Add(new ColumnDefinition());
            var chart=new Grid{Width=212,Height=212,HorizontalAlignment=HorizontalAlignment.Left};var canvas=new Canvas{Width=212,Height=212};chart.Children.Add(canvas);
            decimal total=result.Slices.Sum();double angle=-90;
            if(total==0)canvas.Children.Add(new Ellipse{Width=212,Height=212,Stroke=Ui.Brush("55888888"),StrokeThickness=28});
            for(int i=0;i<result.Slices.Length;i++)
            {
                decimal value=result.Slices[i];if(value<=0)continue;int index=i;double arc=(double)(value/total)*360;
                Shape shape;
                if(arc>359.999)shape=new Ellipse{Width=212,Height=212,Fill=Ui.Brush(Colors[i])};
                else
                {
                    Point At(double deg)=>new(106+106*Math.Cos(deg*Math.PI/180),106+106*Math.Sin(deg*Math.PI/180));
                    var figure=new PathFigure{StartPoint=new Point(106,106),IsClosed=true};figure.Segments.Add(new LineSegment{Point=At(angle)});figure.Segments.Add(new ArcSegment{Point=At(angle+arc),Size=new Size(106,106),SweepDirection=SweepDirection.Clockwise,IsLargeArc=arc>180});
                    var geometry=new PathGeometry();geometry.Figures.Add(figure);shape=new Microsoft.UI.Xaml.Shapes.Path{Data=geometry,Fill=Ui.Brush(Colors[i])};
                }
                ToolTipService.SetToolTip(shape,Details241(game,profile,result,i));
                shape.PointerEntered+=(s,e)=>shape.Opacity=.8;shape.PointerExited+=(s,e)=>shape.Opacity=1;shape.Tapped+=(s,e)=>inspect(index);canvas.Children.Add(shape);angle+=arc;
            }
            var hole=new Border{Width=140,Height=140,CornerRadius=new CornerRadius(70),Background=Ui.PanelBrush(),IsHitTestVisible=false};chart.Children.Add(hole);
            var label=Ui.Stack(3);label.HorizontalAlignment=HorizontalAlignment.Center;label.VerticalAlignment=VerticalAlignment.Center;var count=Ui.Text(total.ToString("N1"),27,true);count.HorizontalAlignment=HorizontalAlignment.Center;label.Children.Add(count);label.Children.Add(Ui.Text("预计新增折合抽数",11,false,true));chart.Children.Add(label);grid.Children.Add(chart);
            var legend=Ui.Stack(8);legend.VerticalAlignment=VerticalAlignment.Center;
            for(int i=0;i<result.Slices.Length;i++)
            {
                int index=i;var row=Ui.Horizontal(8);row.Children.Add(new Ellipse{Width=9,Height=9,Fill=Ui.Brush(Colors[i])});row.Children.Add(Ui.Text(PullSavings231.Categories[i],12));row.Children.Add(Ui.Text(result.Slices[i].ToString("N2")+" "+L10n.T("抽"),12,true));
                var button=Ui.Button(PullSavings231.Categories[i],()=>inspect(index));button.Content=row;ToolTipService.SetToolTip(button,Details241(game,profile,result,i));button.Padding=new Thickness(5,1,5,1);button.MinHeight=27;button.HorizontalAlignment=HorizontalAlignment.Stretch;button.HorizontalContentAlignment=HorizontalAlignment.Left;legend.Children.Add(button);
            }
            Grid.SetColumn(legend,1);grid.Children.Add(legend);return grid;
        }
    }
    internal sealed record SavingsLedgerRow231(PullSavings231.Income Income)
    {
        public string Name=>L10n.T(Income.Name)+(Income.Excluded?" · "+L10n.T("已领取／排除"):"");
        public string Date=>Income.At.ToString("yyyy-MM-dd HH:mm")+" · "+L10n.T(Income.Category)+(Income.Estimated?" · "+L10n.T("预估"):"");
        public string Amount=>Income.Currency.ToString("N0")+" / "+Income.Tickets.ToString("N0")+" / "+Income.Premium.ToString("N0");
    }
}
