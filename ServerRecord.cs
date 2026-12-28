// Copyright (c) 2022-present, Trail of Bits, Inc.
// All rights reserved.
//
// This source code is licensed in accordance with the terms specified in
// the LICENSE file found in the root directory of this source tree.
//
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml;
using NtApiDotNet.Ndr;
using NtApiDotNet.Win32;

namespace RpcInvestigator
{
    // NtApiDotNet's built-in record format uses BinaryFormatter. Keep the
    // object graph, including shared and recursive types, inside a data contract.
    internal static class ServerRecord
    {
        private static readonly DataContractSerializer Serializer = new(typeof(RpcServer),
            new DataContractSerializerSettings
            {
                PreserveObjectReferences = true,
                MaxItemsInObjectGraph = 1_000_000,
                // Resolve polymorphic fields from the installed model assembly only.
                KnownTypes = typeof(RpcServer).Assembly.GetExportedTypes()
                    .Where(type => !type.IsAbstract && (type.IsSubclassOf(typeof(NdrBaseTypeReference))
                        || type.IsSubclassOf(typeof(NdrExpression))
                        || type.IsSubclassOf(typeof(NdrProcedureParameter))))
                    .Append(typeof(List<NdrExpression>))
                    .Append(typeof(ReadOnlyCollection<NdrExpression>))
            });

        static ServerRecord()
        {
            Serializer.SetSerializationSurrogateProvider(new ExpressionTypeSurrogate());
        }

        // NtApiDotNet uses zero for an empty expression. This value has no
        // enum name, so store the underlying integer for this field.
        internal sealed class ExpressionTypeSurrogate : ISerializationSurrogateProvider
        {
            public Type GetSurrogateType(Type type) =>
                type == typeof(NdrExpressionType) ? typeof(int) : type;

            public object GetObjectToSerialize(object value, Type targetType) =>
                value is NdrExpressionType kind ? (int)kind : value;

            public object GetDeserializedObject(object value, Type targetType) =>
                targetType == typeof(NdrExpressionType) ? (NdrExpressionType)(int)value : value;
        }

        internal static byte[] Write(RpcServer server)
        {
            using var stream = new MemoryStream();
            using (var writer = XmlDictionaryWriter.CreateBinaryWriter(stream))
            {
                Serializer.WriteObject(writer, server);
            }
            return stream.ToArray();
        }

        internal static RpcServer Read(byte[] record)
        {
            // Some valid nested types exceed the reader's default depth of 32.
            using var reader = XmlDictionaryReader.CreateBinaryReader(record,
                new XmlDictionaryReaderQuotas { MaxDepth = 256 });
            return (RpcServer)Serializer.ReadObject(reader)
                ?? throw new InvalidDataException("Missing server in the library record.");
        }
    }
}
