using SpeedyAPI;
using System;
using System.Diagnostics;
using System.ServiceProcess;
using System.Configuration;
using System.Data.SqlClient;

namespace SpeedyListener
{
    public partial class SpeedyListener : ServiceBase
    {
        private EventLog oLog;
        private OrderConnection FOrderConnection = null;
        private readonly string RemoteIP = ConfigurationManager.AppSettings["RemoteIP"];
        private readonly int RemotePort = int.Parse(ConfigurationManager.AppSettings["RemotePort"]);
        private readonly int TimeoutSec = int.Parse(ConfigurationManager.AppSettings["TimeoutSec"]);
        private readonly string LogonID = ConfigurationManager.AppSettings["LogonID"];
        private readonly string PASSWD = ConfigurationManager.AppSettings["PASSWD"];
        private readonly string ACCOUNT = ConfigurationManager.AppSettings["ACCOUNT"];
        private readonly string DBConnectionString = ConfigurationManager.ConnectionStrings["DBConnectionString"].ToString();
        private readonly int ConnectionType = int.Parse(ConfigurationManager.AppSettings["ConnectionType"]);

        /// <summary>
        /// 初始化設定
        /// </summary>
        public SpeedyListener()
        {
            InitializeComponent();
            AutoLog = false; //關掉AutoLog，自己紀錄事件
            oLog = new EventLog();

            if (!EventLog.SourceExists("Speedy Listener Services"))//如果沒有目錄就建立
            {
                EventLog.CreateEventSource("Speedy Listener Services", "Speedy Listener");
            }
            //將Log物件指向指定的服務目錄
            oLog.Source = "Speedy Listener Services";

            FOrderConnection = new OrderConnection();
            FOrderConnection.OnConnected += FOrderConnection_OnConnected;//委派連線事件
            FOrderConnection.OnDisconnected += FOrderConnection_OnDisconnected;//委派連線中斷事件
            FOrderConnection.OnLogonReply += FOrderConnection_OnLogon;//委派登入事件
            FOrderConnection.OnRecoverFinished += FOrderConnection_OnRecoverFinished;
            FOrderConnection.OnExecutionReport += FOrderConnection_OnExecutionReport;

        }
        /// <summary>
        /// Speedy監聽服務啟動
        /// </summary>
        /// <param name="args"></param>
        protected override void OnStart(string[] args)
        {
            oLog.WriteEntry($"Speedy監聽服務啟動");
            //Create a connection object with a unique name.
            FOrderConnection.Create2("ListenerClient@" + System.Net.Dns.GetHostName());
            //Connect to the Speedy Order Gateway
            FOrderConnection.Connect2(RemoteIP, RemotePort, TimeoutSec);
            //Logon to the Speedy Order Gateway
            FOrderConnection.Logon(LogonID, PASSWD, ACCOUNT, (ConnectionTypeEnum)ConnectionType);
            //設定訊息語言
            FOrderConnection.SetLanguage(MessageLanguageEnum.mlChinese);
            //資料庫連線測試
            DBTest();
        }
        /// <summary>
        /// Speedy監聽服務停止
        /// </summary>
        protected override void OnStop()
        {
            oLog.WriteEntry($"Speedy監聽服務停止", EventLogEntryType.Warning);
            FOrderConnection.Disconnect();//中斷連線
            FOrderConnection.Destroy();//釋放資源
            oLog = null;
        }
        #region 事件處理     
        /// <summary>
        /// Speedy主機連線成功
        /// </summary>
        private void FOrderConnection_OnConnected()
        {
            oLog.WriteEntry($"Speedy主機{RemoteIP}連線成功");
        }
        /// <summary>
        /// Speedy主機連線中斷
        /// </summary>
        private void FOrderConnection_OnDisconnected()
        {
            oLog.WriteEntry($"Speedy主機{RemoteIP}連線中斷", EventLogEntryType.Warning);
        }
        /// <summary>
        /// Speedy主機登入成功
        /// </summary>
        /// <param name="ReplyMessage"></param>
        /// <param name="Result"></param>
        /// <param name="ConnectionID"></param>
        private void FOrderConnection_OnLogon(string ReplyMessage, LogonResultEnum Result, int ConnectionID)
        {
            if (Result == LogonResultEnum.lrOK)
            {
                oLog.WriteEntry($"登入成功 ，LogonID={LogonID}，ACCOUNT={ACCOUNT}，ConnectionID={ConnectionID} ，ConnectionType={(ConnectionTypeEnum)ConnectionType}，回應訊息={ReplyMessage}");
            }
            else
            {
                oLog.WriteEntry($"{ LogonID}登入失敗回應訊息={ReplyMessage}", EventLogEntryType.Error);
            }
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="Count"></param>
        private void FOrderConnection_OnRecoverFinished(int Count)
        {
            oLog.WriteEntry($"OnRecoverFinished : Recover  {Count } execution finished");
        }
        /// <summary>
        /// 
        /// </summary>
        /// <param name="Msg"></param>
        /// <param name="PossDup"></param>
        private void FOrderConnection_OnExecutionReport(ExecutionReportMessage Msg, ExecDupEnum PossDup)
        {
            try
            {
                oLog.WriteEntry($"OnExecutionReport：" +
                    $"ExecType= {Msg.ExecType} , " +
                    $"Msg.OrderStatus= { Msg.OrderStatus} , " +
                    $"PossDup={ PossDup } , " +
                    $"ExecID={ Msg.ExecID }, " +
                    $"OrderID={Msg.OrderID}");
                //成交回報寫入DB
                InsertDB(Msg);           
            }
            catch (Exception ex)
            {
                oLog.WriteEntry($"OnExecutionReport Error： {ex.Message}{ex.StackTrace}", EventLogEntryType.Error);
            }
        }
        #endregion
        #region 資料庫處理
      
        /// <summary>
        /// 將委託回報訊息寫入DB
        /// </summary>
        /// <param name="Msg"></param>
        private void InsertDB(ExecutionReportMessage Msg)
        {
            // define INSERT query with parameters
            string strSQL = "INSERT INTO [ODS].[Speedy].[ExecutionReport]" +
                                        "           ([Account]" +
                                        "           ,[AccountFlag]" +
                                        "           ,[AE]" +
                                        "           ,[BeforeQty]" +
                                        "           ,[BrokerID]" +
                                        "           ,[ClOrdID]" +
                                        "           ,[ConnectionID]" +
                                        "           ,[CumQty]" +
                                        "           ,[CxlRejResponseTo]" +
                                        "           ,[Data]" +
                                        "           ,[EUREX2TAIFEX]" +
                                        "           ,[EventType]" +
                                        "           ,[ExchangeCode]" +
                                        "           ,[ExecID]" +
                                        "           ,[ExecRestatementReason]" +
                                        "           ,[ExecTransType]" +
                                        "           ,[ExecType]" +
                                        "           ,[GatewayData]" +
                                        "           ,[Instance]" +
                                        "           ,[LastPx]" +
                                        "           ,[LastQty]" +
                                        "           ,[LeavesQty]" +
                                        "           ,[LegPrice1]" +
                                        "           ,[LegPrice2]" +
                                        "           ,[LegQty1]" +
                                        "           ,[LegQty2]" +
                                        "           ,[LegSide1]" +
                                        "           ,[LegSide2]" +
                                        "           ,[LegSymbol1]" +
                                        "           ,[LegSymbol2]" +
                                        "           ,[LINBRN]" +
                                        "           ,[Market]" +
                                        "           ,[MaturityMonthYear]" +
                                        "           ,[MessageType]" +
                                        "           ,[NID]" +
                                        "           ,[OrderID]" +
                                        "           ,[OrderQty]" +
                                        "           ,[OrderStatus]" +
                                        "           ,[OrderType]" +
                                        "           ,[OrdRejReason]" +
                                        "           ,[OrigClOrdID]" +
                                        "           ,[OrigTransactTime]" +
                                        "           ,[PositionEffect]" +
                                        "           ,[Price]" +
                                        "           ,[PriceBase]" +
                                        "           ,[ReportSeq]" +
                                        "           ,[Side]" +
                                        "           ,[Src]" +
                                        "           ,[StopPx]" +
                                        "           ,[StrikePrice]" +
                                        "           ,[Symbol]" +
                                        "           ,[Text]" +
                                        "           ,[TimeInForce]" +
                                        "           ,[TMPExecType]" +
                                        "           ,[TMPSessionID]" +
                                        "           ,[TMPUniqueID]" +
                                        "           ,[TradingSessionID]" +
                                        "           ,[TransactTime]" +
                                        "           ,[TSEExchangeCode]" +
                                        "           ,[TSEObjectBroker]" +
                                        "           ,[TSEOrderType]" +
                                        "           ,[TSETradeKind]" +
                                        "           ,[Value])" +
                                        "     VALUES" +
                                        "           (@Account" +
                                        "           ,@AccountFlag" +
                                        "           ,@AE" +
                                        "           ,@BeforeQty" +
                                        "           ,@BrokerID" +
                                        "           ,@ClOrdID" +
                                        "           ,@ConnectionID" +
                                        "           ,@CumQty" +
                                        "           ,@CxlRejResponseTo" +
                                        "           ,@Data" +
                                        "           ,@EUREX2TAIFEX" +
                                        "           ,@EventType" +
                                        "           ,@ExchangeCode" +
                                        "           ,@ExecID" +
                                        "           ,@ExecRestatementReason" +
                                        "           ,@ExecTransType" +
                                        "           ,@ExecType" +
                                        "           ,@GatewayData" +
                                        "           ,@Instance" +
                                        "           ,@LastPx" +
                                        "           ,@LastQty" +
                                        "           ,@LeavesQty" +
                                        "           ,@LegPrice1" +
                                        "           ,@LegPrice2" +
                                        "           ,@LegQty1" +
                                        "           ,@LegQty2" +
                                        "           ,@LegSide1" +
                                        "           ,@LegSide2" +
                                        "           ,@LegSymbol1" +
                                        "           ,@LegSymbol2" +
                                        "           ,@LINBRN" +
                                        "           ,@Market" +
                                        "           ,@MaturityMonthYear" +
                                        "           ,@MessageType" +
                                        "           ,@NID" +
                                        "           ,@OrderID" +
                                        "           ,@OrderQty" +
                                        "           ,@OrderStatus" +
                                        "           ,@OrderType" +
                                        "           ,@OrdRejReason" +
                                        "           ,@OrigClOrdID" +
                                        "           ,@OrigTransactTime" +
                                        "           ,@PositionEffect" +
                                        "           ,@Price" +
                                        "           ,@PriceBase" +
                                        "           ,@ReportSeq" +
                                        "           ,@Side" +
                                        "           ,@Src" +
                                        "           ,@StopPx" +
                                        "           ,@StrikePrice" +
                                        "           ,@Symbol" +
                                        "           ,@Text" +
                                        "           ,@TimeInForce" +
                                        "           ,@TMPExecType" +
                                        "           ,@TMPSessionID" +
                                        "           ,@TMPUniqueID" +
                                        "           ,@TradingSessionID" +
                                        "           ,@TransactTime" +
                                        "           ,@TSEExchangeCode" +
                                        "           ,@TSEObjectBroker" +
                                        "           ,@TSEOrderType" +
                                        "           ,@TSETradeKind" +
                                        "           ,@Value)";
            try
            {
                // create connection and command
                using (SqlConnection conn = new SqlConnection(DBConnectionString))
                {
                    using (SqlCommand cmd = new SqlCommand(strSQL, conn))
                    {
                        cmd.Parameters.AddWithValue("@Account",((object)Msg.Account?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@AccountFlag",((object)Msg.AccountFlag?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@AE",((object)Msg.AE?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@BeforeQty",((object)Msg.BeforeQty?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@BrokerID",((object)Msg.BrokerID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ClOrdID",((object)Msg.ClOrdID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ConnectionID",((object)Msg.ConnectionID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@CumQty",((object)Msg.CumQty?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@CxlRejResponseTo",((object)Msg.CxlRejResponseTo?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Data",((object)Msg.Data?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@EUREX2TAIFEX",(((object)Msg.EUREX2TAIFEX) ?? DBNull.Value?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@EventType",((object)Msg.EventType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ExchangeCode",((object)Msg.ExchangeCode?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ExecID",((object)Msg.ExecID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ExecRestatementReason",((object)Msg.ExecRestatementReason?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ExecTransType",((object)Msg.ExecTransType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ExecType",((object)Msg.ExecType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@GatewayData",( ((object)Msg.GatewayData) ?? DBNull.Value?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Instance",((object)""?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LastPx",((object)Msg.LastPx?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LastQty",((object)Msg.LastQty?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LeavesQty",((object)Msg.LeavesQty?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegPrice1",((object)Msg.LegPrice1?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegPrice2",((object)Msg.LegPrice2?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegQty1",((object)Msg.LegQty1?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegQty2",((object)Msg.LegQty2?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegSide1",((object)Msg.LegSide1?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegSide2",((object)Msg.LegSide2?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegSymbol1",((object)Msg.LegSymbol1?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LegSymbol2",((object)Msg.LegSymbol2?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@LINBRN",((object)Msg.LINBRN?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Market",((object)Msg.Market?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@MaturityMonthYear",((object)Msg.MaturityMonthYear?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@MessageType",((object)Msg.MessageType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@NID",((object) Msg.NID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrderID",((object)Msg.OrderID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrderQty",((object)Msg.OrderQty?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrderStatus",((object)Msg.OrderStatus?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrderType",((object)Msg.OrderType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrdRejReason",((object)Msg.OrdRejReason?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrigClOrdID",((object)Msg.OrigClOrdID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@OrigTransactTime",((object)Msg.OrigTransactTime?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@PositionEffect",((object)Msg.PositionEffect?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Price",((object)Msg.Price?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@PriceBase",((object)Msg.PriceBase?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@ReportSeq",((object)Msg.ReportSeq?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Side",((object)Msg.Side?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Src",((object)Msg.Src?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@StopPx",((object)Msg.StopPx?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@StrikePrice",((object)Msg.StrikePrice?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Symbol",((object)Msg.Symbol?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Text",((object)Msg.Text?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TimeInForce",((object)Msg.TimeInForce?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TMPExecType",((object)Msg.TMPExecType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TMPSessionID",((object)Msg.TMPSessionID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TMPUniqueID",((object)Msg.TMPUniqueID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TradingSessionID",((object)Msg.TradingSessionID?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TransactTime",((object)Msg.TransactTime?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TSEExchangeCode",((object)Msg.TSEExchangeCode?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TSEObjectBroker",((object)Msg.TSEObjectBroker?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TSEOrderType",((object)Msg.TSEOrderType?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@TSETradeKind",((object)Msg.TSETradeKind?? DBNull.Value));
                        cmd.Parameters.AddWithValue("@Value",((object)""?? DBNull.Value));
                        conn.Open();
                        int result = cmd.ExecuteNonQuery();
                        if (result == 1)
                        {
                            oLog.WriteEntry($"ExecID={Msg.ExecID}寫入資料庫成功");
                        }
                        else
                        {
                            oLog.WriteEntry($"ExecID={Msg.ExecID}寫入資料庫失敗", EventLogEntryType.Error);
                        }
                        conn.Close();
                    }
                }
            }
             catch (Exception ex)
            {
                oLog.WriteEntry($"ExecID={Msg.ExecID}寫入資料庫錯誤 {ex.Message}{ex.StackTrace}", EventLogEntryType.Error);
            }

        }

        private void DBTest()
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(DBConnectionString))
                {
                    string strSQL = "SELECT @@SERVERNAME+'-'+@@VERSION";
                    using (SqlCommand command = new SqlCommand(strSQL, conn))
                    {
                        conn.Open();
                        string result = (string)command.ExecuteScalar();
                        oLog.WriteEntry($"資料庫連線成功，{result}");
                        conn.Close();
                    }
                }
            }
            catch (Exception ex)
            {
                oLog.WriteEntry($"資料庫連線失敗：{ex.Message}{ex.StackTrace}", EventLogEntryType.Error);
            }
        }
        
        #endregion
    }
}

       

