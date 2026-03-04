import { useEffect, useRef } from 'react';
import * as signalR from '@microsoft/signalr';
import { db } from '../db/schema';

const HUB_URL = (import.meta.env.VITE_API_URL?.replace('/api', '') || 'http://localhost:5000') + '/hubs/tables';

export const useSignalR = (onDataChanged?: (type: string) => void) => {
    const connectionRef = useRef<signalR.HubConnection | null>(null);

    useEffect(() => {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl(HUB_URL)
            .withAutomaticReconnect()
            .build();

        connection.on("ReceiveTableStatusUpdate", async (tableId: string, status: string) => {
            console.log('SignalR: Table Status Update', tableId, status);
            await db.snookerTables.update(tableId, { status: status as any });
        });

        connection.on("OnSessionStarted", async (sessionId: string, tableId: string) => {
            console.log('SignalR: Session Started', sessionId, tableId);
            await db.snookerTables.update(tableId, { status: 'Occupied' });
        });

        connection.on("OnSessionEnded", async (sessionId: string, tableId: string) => {
            console.log('SignalR: Session Ended', sessionId, tableId);
            await db.snookerTables.update(tableId, { status: 'Available' });
        });

        connection.on("OnDataChanged", (type: string) => {
            console.log('SignalR: Data Changed', type);
            if (onDataChanged) onDataChanged(type);
        });

        connection.start()
            .then(() => console.log('SignalR Connected'))
            .catch(err => console.error('SignalR Connection Error: ', err));

        connectionRef.current = connection;

        return () => {
            connection.stop();
        };
    }, []);

    return connectionRef.current;
};
