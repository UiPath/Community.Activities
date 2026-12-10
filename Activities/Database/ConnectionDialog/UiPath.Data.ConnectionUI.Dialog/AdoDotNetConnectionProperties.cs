using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using UiPath.Data.ConnectionUI.Dialog.Properties;
using UiPath.Database;
using UiPath.Database.Extensibility;

namespace UiPath.Data.ConnectionUI.Dialog
{

    public class AdoDotNetConnectionProperties : IDataConnectionProperties, ICustomTypeDescriptor
    {
        private readonly string _providerName;
        private readonly DbConnectionStringBuilder _connectionStringBuilder;
        private readonly HashSet<string> _errorProperties = new HashSet<string>();
        public event EventHandler PropertyChanged;
        public event EventHandler PropertyValueChanged;
        public event EventHandler ErrorValidating;
        private bool _hasErrors;

        #region Public Properties
        public bool HasErrors
        {
            get
            {
                return _hasErrors;
            }
        }

        public DbConnectionStringBuilder ConnectionStringBuilder
        {
            get
            {
                return _connectionStringBuilder;
            }
        }

        public virtual bool IsExtensible
        {
            get
            {
                return !_connectionStringBuilder.IsFixedSize;
            }
        }

        public virtual bool IsComplete
        {
            get
            {
                return true;
            }
        }

        public HashSet<string> ErrorProperties
        {
            get
            {
                return _errorProperties;
            }
        }

        #endregion

        protected virtual PropertyDescriptor DefaultProperty
        {
            get
            {
                return TypeDescriptor.GetDefaultProperty(_connectionStringBuilder, true);
            }
        }

        public AdoDotNetConnectionProperties(string providerName)
        {
            Debug.Assert(providerName != null);
            _providerName = providerName;

            // The same FIPS mode rule as Database Connect: Oracle and package providers are refused (and in FIPS mode
            // RegisterExtraFactories registers none of them).
            DatabaseProviders.EnsureAllowedInFipsMode(providerName);
            DatabaseHelper.RegisterFactories(true);
            DatabaseHelper.RegisterExtraFactories();

            //SqlConnectionStringBuilder
            // Create an underlying connection string builder object
            DbProviderFactory factory = null;
            try
            {
                factory = DbProviderFactories.GetFactory(providerName);
            }
            catch
            {
                throw;
            }
            Debug.Assert(factory != null);
            _connectionStringBuilder = factory.CreateConnectionStringBuilder();
            Debug.Assert(_connectionStringBuilder != null);
            _connectionStringBuilder.BrowsableConnectionString = false;
        }

        public virtual void Reset()
        {
            _connectionStringBuilder.Clear();
            OnPropertyChanged(EventArgs.Empty);
        }

        public virtual void Reset(string propertyName)
        {
            if (_connectionStringBuilder.ContainsKey(propertyName))
            {
                _connectionStringBuilder.Remove(propertyName);
                OnPropertyChanged(EventArgs.Empty);
            }
        }

        public virtual void Add(string propertyName)
        {
            if (!_connectionStringBuilder.ContainsKey(propertyName))
            {
                _connectionStringBuilder.Add(propertyName, string.Empty);
                OnPropertyChanged(EventArgs.Empty);
            }
        }

        public virtual bool Contains(string propertyName)
        {
            return _connectionStringBuilder.ContainsKey(propertyName);
        }

        public virtual void Parse(string s)
        {
            // The dialog edits the user's own connection string for their own database connection; nothing is shared or elevated.
#pragma warning disable S6641 // Connection string built from a desktop UI control, by design
            _connectionStringBuilder.ConnectionString = s;
#pragma warning restore S6641
            OnPropertyChanged(EventArgs.Empty);
        }

        public virtual void Remove(string propertyName)
        {
            if (_connectionStringBuilder.ContainsKey(propertyName))
            {
                _connectionStringBuilder.Remove(propertyName);
                OnPropertyChanged(EventArgs.Empty);
            }
        }

        public virtual void Test()
        {
            string testString = ToTestString();

            // If the connection string is empty, don't even bother testing
            if (testString == null || testString.Length == 0)
            {
                throw new InvalidOperationException(Resources.AdoDotNetConnectionProperties_NoProperties);
            }
            // Create a connection object
            DbConnection connection;
            switch (_providerName)
            {
                case DatabaseConstants.SqlServerProvider:
                    connection = new SqlConnection(testString);
                    break;
                default:
                    DatabaseProviders.EnsureAllowedInFipsMode(_providerName);
                    DbProviderFactory factory = DbProviderFactories.GetFactory(_providerName);
                    Debug.Assert(factory != null);
                    connection = factory.CreateConnection();
                    break;
            }

            Debug.Assert(connection != null);
            // Try to open it
            try
            {
                connection.ConnectionString = testString;
                connection.Open();
                Inspect(connection);
            }
            finally
            {
                connection.Dispose();
            }
        }

        public virtual string ToDisplayString()
        {
            PropertyDescriptorCollection sensitiveProperties = TypeDescriptor.GetProperties(_connectionStringBuilder, new Attribute[] { PasswordPropertyTextAttribute.Yes });
            List<KeyValuePair<string, object>> savedValues = new List<KeyValuePair<string, object>>();
            foreach (PropertyDescriptor sensitiveProperty in sensitiveProperties)
            {
                string propertyName = sensitiveProperty.DisplayName;
                if (ConnectionStringBuilder.ShouldSerialize(propertyName))
                {
                    savedValues.Add(new KeyValuePair<string, object>(propertyName, ConnectionStringBuilder[propertyName]));
                    ConnectionStringBuilder.Remove(propertyName);
                }
            }
            try
            {
                return ConnectionStringBuilder.ConnectionString;
            }
            finally
            {
                foreach (KeyValuePair<string, object> savedValue in savedValues)
                {
                    if (savedValue.Value != null)
                    {
                        ConnectionStringBuilder[savedValue.Key] = savedValue.Value;
                    }
                }
            }
        }

        public virtual string ToFullString()
        {
            return _connectionStringBuilder.ConnectionString;
        }

        public virtual object this[string propertyName]
        {
            get
            {
                // Property name must not be null
                if (propertyName == null)
                {
                    throw new ArgumentNullException("propertyName");
                }

                // If property doesn't exist, just return null
                if (!_connectionStringBuilder.TryGetValue(propertyName, out object testValue))
                {
                    return null;
                }

                // If property value has been set, return this value
                if (_connectionStringBuilder.ShouldSerialize(propertyName))
                {
                    return _connectionStringBuilder[propertyName];
                }

                // Get the property's default value (if any)
                object val = _connectionStringBuilder[propertyName];

                // If a default value exists, return it
                if (val != null)
                {
                    return val;
                }

                // No value has been set and no default value exists, so return DBNull.Value
                return DBNull.Value;
            }
            set
            {
                // Property name must not be null
                if (propertyName == null)
                {
                    throw new ArgumentNullException("propertyName");
                }

                // Remove the value
                _connectionStringBuilder.Remove(propertyName);

                // Handle cases where value is DBNull.Value
                if (value == DBNull.Value)
                {
                    // Leave the property in the reset state
                    OnPropertyChanged(EventArgs.Empty);
                    return;
                }

                // Get the property's default value (if any)
                _connectionStringBuilder.TryGetValue(propertyName, out object val);

                // Set the value
                _connectionStringBuilder[propertyName] = value;

                // If the value is equal to the default, remove it again
                if (Equals(val, value))
                {
                    _connectionStringBuilder.Remove(propertyName);
                }

                OnPropertyChanged(EventArgs.Empty);
            }
        }

        protected virtual void Inspect(DbConnection connection)
        {
        }

        protected virtual string ToTestString()
        {
            return _connectionStringBuilder.ConnectionString;
        }

        protected virtual PropertyDescriptorCollection GetProperties(Attribute[] attributes)
        {
            var baseP = TypeDescriptor.GetProperties(_connectionStringBuilder, attributes);

            var props = new List<PropertyDescriptor>();
            foreach (PropertyDescriptor p in baseP)
            {
                bool isSensitive = false;
                foreach (Attribute pwd in p.Attributes)
                    if (pwd is PasswordPropertyTextAttribute)
                        isSensitive = true;
                if (isSensitive)
                    continue;
                Attribute[] a = new Attribute[p.Attributes.Count];
                p.Attributes.CopyTo(a, 0);
                props.Add(new KeyValuePropertyDescriptor(p, a));
            }

            //we clear the duplicates - an issue on .NET Core where we have a merge of keys and properties
            var duplicates = new List<PropertyDescriptor>();
            foreach (var prop in props)
            {
                var name = prop.Name;
                var trimmedName = name.Replace(" ", "");
                if (trimmedName == name && (props.Count(x => x.Name.Replace(" ", "") == trimmedName) > 1))
                    duplicates.Add(prop);
            }
            foreach (var prop in duplicates)
                props.Remove(prop);
            return new PropertyDescriptorCollection(props.ToArray());
        }

        protected virtual void OnPropertyChanged(EventArgs e)
        {
            PropertyChanged?.Invoke(this, e);
        }

        protected virtual void OnPropertyValueChanged(EventArgs e)
        {
            PropertyValueChanged?.Invoke(this, e);
        }

        protected virtual void OnErrorValidating(EventArgs e)
        {
            ErrorValidating?.Invoke(this, e);
        }

        #region ICustomTypeDescriptor implementation

        public string GetClassName()
        {
            return TypeDescriptor.GetClassName(_connectionStringBuilder);
        }

        public string GetComponentName()
        {
            return TypeDescriptor.GetComponentName(_connectionStringBuilder);
        }

        public AttributeCollection GetAttributes()
        {
            return TypeDescriptor.GetAttributes(_connectionStringBuilder);
        }

        public object GetEditor(Type editorBaseType)
        {
            return TypeDescriptor.GetEditor(_connectionStringBuilder, editorBaseType);
        }

        public TypeConverter GetConverter()
        {
            return TypeDescriptor.GetConverter(_connectionStringBuilder);
        }

        public PropertyDescriptor GetDefaultProperty()
        {
            return DefaultProperty;
        }

        public PropertyDescriptorCollection GetProperties()
        {
            return GetProperties(new Attribute[1] { new BrowsableAttribute(true) });
        }

        PropertyDescriptorCollection ICustomTypeDescriptor.GetProperties(Attribute[] attributes)
        {
            return GetProperties(attributes);
        }

        public EventDescriptor GetDefaultEvent()
        {
            return TypeDescriptor.GetDefaultEvent(_connectionStringBuilder);
        }

        public EventDescriptorCollection GetEvents()
        {
            return TypeDescriptor.GetEvents(_connectionStringBuilder);
        }

        public EventDescriptorCollection GetEvents(Attribute[] attributes)
        {
            return TypeDescriptor.GetEvents(_connectionStringBuilder, attributes);
        }

        public object GetPropertyOwner(PropertyDescriptor pd)
        {
            return _connectionStringBuilder;

        }
        #endregion ICustomTypeDescriptor implementation

        private class KeyValuePropertyDescriptor : PropertyDescriptor
        {
            private readonly PropertyDescriptor m_Property;

            #region Public Properties
            public override string Name
            {
                get
                {
                    return m_Property.Name;
                }
            }

            public override Type ComponentType
            {
                get
                {
                    return m_Property.ComponentType;
                }
            }

            public override string Description
            {
                get
                {
                    return m_Property.Description;
                }
            }

            public override string Category
            {
                get
                {
                    return m_Property.Category;
                }
            }

            public override string DisplayName
            {
                get
                {
                    return m_Property.DisplayName;
                }

            }

            public override bool IsReadOnly
            {
                get
                {
                    return m_Property.IsReadOnly;
                }
            }

            public override Type PropertyType
            {

                get
                {
                    if ((m_Property != null) && (m_Property.PropertyType != null))
                    {
                        return m_Property.PropertyType;
                    }
                    else
                    {
                        return System.Type.Missing.GetType();

                    }
                }
            }
            #endregion

            public KeyValuePropertyDescriptor(PropertyDescriptor myProperty, Attribute[] attrs)
            : base(myProperty.Name, attrs)
            {
                m_Property = myProperty;
            }

            public override bool CanResetValue(object component)
            {
                return false;
            }

            public override object GetValue(object component)
            {
                var conProp = (AdoDotNetConnectionProperties)component;
                var connStrB = conProp.ConnectionStringBuilder;
                connStrB.TryGetValue(m_Property.DisplayName, out var val);
                try
                {
                    if (m_Property.Converter.CanConvertTo(m_Property.PropertyType))
                        val = m_Property.Converter.ConvertTo(val, m_Property.PropertyType);
                }
                catch (Exception)
                {
                    // The value cannot be converted for display: show it as it is.
                }
                conProp._errorProperties.Remove(m_Property.DisplayName);
                conProp.OnErrorValidating(EventArgs.Empty);
                return val;
            }

            public override void ResetValue(object component)
            {
                // Nothing to reset: the value lives in the connection string builder.
            }

            public override bool ShouldSerializeValue(object component)
            {
                return false;
            }

            public override void SetValue(object component, object value)
            {
                AdoDotNetConnectionProperties conProp = (AdoDotNetConnectionProperties)component;
                var connStrB = conProp.ConnectionStringBuilder;

                try
                {
                    conProp._hasErrors = false;

                    if (m_Property.Converter.CanConvertFrom(value.GetType()))
                        value = m_Property.Converter.ConvertFrom(value);
                    if (value is string && string.IsNullOrEmpty((string)value))
                        value = null;

                    connStrB[m_Property.DisplayName] = value;
                }
                catch (Exception)
                {
                    conProp._errorProperties.Add(m_Property.DisplayName);
                    conProp._hasErrors = true;
                    conProp.OnErrorValidating(EventArgs.Empty);
                }
                conProp.OnPropertyValueChanged(EventArgs.Empty);
            }
        }
    }
}
