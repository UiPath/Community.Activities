#if WINDOWS
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using UiPath.Data.ConnectionUI.Dialog;
using UiPath.Data.ConnectionUI.Dialog.Controls;
using Xunit;

namespace UiPath.Database.Tests
{
    /// <summary>The Oracle page of the connection dialog: how its fields become the connection string.</summary>
    public class OracleConnectionUIControlTests
    {
        private const string ServiceDataSource = "(DESCRIPTION = (ADDRESS_LIST = (ADDRESS = (PROTOCOL = TCP)(HOST = db.example)(PORT = 1521)))(CONNECT_DATA = (SERVER = DEDICATED)(SERVICE_NAME = ORCL)))";
        private const string SidDataSource = "(DESCRIPTION = (ADDRESS_LIST = (ADDRESS = (PROTOCOL = TCP)(HOST = db.example)(PORT = 1521)))(CONNECT_DATA = (SERVER = DEDICATED)(SID = XE)))";

        [Fact]
        public void TheFieldsBuildTheDataSourceAndTheCredentials()
        {
            RunOnStaThread(() =>
            {
                var properties = new OracleConnectionProperties();
                var control = new OracleConnectionUIControl();
                control.Initialize(properties);

                control.Server = "db.example";
                control.Port = "1521";
                control.Service = "ORCL";
                Assert.Equal(ServiceDataSource, properties[DatabaseConstants.Data_Source]);

                control.SID = "XE";
                control.UseSID = true;
                Assert.Equal(SidDataSource, properties[DatabaseConstants.Data_Source]);
                Assert.Equal(("db.example", "1521", "ORCL", "XE", true), (control.Server, control.Port, control.Service, control.SID, control.UseSID));

                control.UserName = " scott ";
                control.Password = " tiger ";
                control.SavePassword = true;
                Assert.Equal("scott", control.UserName);
                Assert.Equal("tiger", control.Password);
                Assert.True(control.SavePassword);

                control.SavePassword = false;
                Assert.False(control.SavePassword);
            });
        }

        [Fact]
        public void Initialize_RefusesMissingOrOtherConnectionProperties()
        {
            RunOnStaThread(() =>
            {
                var control = new OracleConnectionUIControl();
                Assert.Throws<ArgumentNullException>(() => control.Initialize(null));
                Assert.Throws<ArgumentException>(() => control.Initialize(new AdoDotNetConnectionProperties(DatabaseConstants.SQLiteProvider)));
            });
        }

        // WPF controls need a single-threaded apartment.
        private static void RunOnStaThread(Action test)
        {
            ExceptionDispatchInfo failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    test();
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            failure?.Throw();
        }
    }
}
#endif
